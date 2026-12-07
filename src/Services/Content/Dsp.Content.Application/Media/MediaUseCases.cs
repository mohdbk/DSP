using Dsp.Platform.Application.Security;
using System.Security.Cryptography;
using Dsp.Content.Application.Abstractions;
using Dsp.Content.Application.Slides;
using Dsp.Content.Domain.Media;
using Dsp.Platform.Application.Abstractions;
using Dsp.Platform.Application.Messaging;
using Dsp.Platform.Domain;

namespace Dsp.Content.Application.Media;

internal static class MediaErrors
{
    public static Error NotFound(Guid id) => Error.NotFound("Content.MediaNotFound", $"Media '{id}' was not found.");
}

public sealed record UploadMediaCommand(string FileName, string ContentType, long Size, Stream Content) : ICommand<MediaDto>;

internal sealed class UploadMediaHandler(IMediaRepository media, IMediaStorage storage, IMalwareScanner scanner, ICurrentUser user, IUnitOfWork uow, TimeProvider clock)
    : ICommandHandler<UploadMediaCommand, MediaDto>
{
    public async Task<Result<MediaDto>> Handle(UploadMediaCommand c, CancellationToken cancellationToken)
    {
        var kind = MediaAsset.Validate(c.FileName, c.ContentType, c.Size);
        if (kind.IsFailure)
        {
            return kind.Error;
        }

        // Spool to a temp file (videos can be large): hash it, then stream it to storage.
        var temp = Path.GetTempFileName();
        try
        {
            await using (var file = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true))
            {
                await c.Content.CopyToAsync(file, cancellationToken);
            }

            await using (var scan = File.OpenRead(temp))
            {
                if (MalwareErrors.For(await scanner.ScanAsync(scan, c.FileName, cancellationToken)) is { } rejected)
                {
                    return rejected;
                }
            }

            string sha256;
            long size;
            await using (var read = File.OpenRead(temp))
            {
                size = read.Length;
                sha256 = Convert.ToHexString(await SHA256.HashDataAsync(read, cancellationToken)).ToLowerInvariant();
            }

            var asset = MediaAsset.Create(kind.Value, c.FileName, c.ContentType, size, sha256, user.UserId, clock.GetUtcNow());
            await using (var upload = File.OpenRead(temp))
            {
                await storage.UploadAsync(asset.StorageKey, upload, size, asset.ContentType, cancellationToken);
            }

            media.Add(asset);
            await uow.SaveChangesAsync(cancellationToken);
            return asset.ToDto();
        }
        finally
        {
            File.Delete(temp);
        }
    }
}

public sealed record ListMediaQuery(MediaKind? Kind) : IQuery<IReadOnlyList<MediaDto>>;

internal sealed class ListMediaHandler(IMediaRepository media) : IQueryHandler<ListMediaQuery, IReadOnlyList<MediaDto>>
{
    public async Task<Result<IReadOnlyList<MediaDto>>> Handle(ListMediaQuery query, CancellationToken cancellationToken) =>
        (await media.ListAsync(query.Kind, cancellationToken)).OrderByDescending(m => m.UploadedAt).Select(m => m.ToDto()).ToList();
}

public sealed record DeleteMediaCommand(Guid Id) : ICommand<Unit>;

internal sealed class DeleteMediaHandler(IMediaRepository media, IHeroSlideRepository slides, IMediaStorage storage, IUnitOfWork uow)
    : ICommandHandler<DeleteMediaCommand, Unit>
{
    public async Task<Result<Unit>> Handle(DeleteMediaCommand command, CancellationToken cancellationToken)
    {
        var asset = await media.GetAsync(command.Id, cancellationToken);
        if (asset is null)
        {
            return MediaErrors.NotFound(command.Id);
        }

        if (await slides.AnyReferencesAsync(asset.Id, cancellationToken))
        {
            return Error.Conflict("Content.MediaInUse", "This media is used by a slide. Remove it from the slide first.");
        }

        media.Remove(asset);
        await uow.SaveChangesAsync(cancellationToken);
        await storage.DeleteAsync(asset.StorageKey, cancellationToken);
        return Unit.Value;
    }
}

/// <summary>Media bytes for streaming (whole file or one range).</summary>
public sealed record MediaContent(Stream? Content, string ContentType, long TotalSize, string ETag, ByteRange? Range, bool NotModified);

public sealed record GetMediaContentQuery(Guid Id, string? RangeHeader, string? IfNoneMatch) : IQuery<MediaContent>;

internal sealed class GetMediaContentHandler(IMediaRepository media, IMediaStorage storage) : IQueryHandler<GetMediaContentQuery, MediaContent>
{
    public async Task<Result<MediaContent>> Handle(GetMediaContentQuery query, CancellationToken cancellationToken)
    {
        var asset = await media.GetAsync(query.Id, cancellationToken);
        if (asset is null)
        {
            return MediaErrors.NotFound(query.Id);
        }

        var etag = $"\"{asset.Sha256}\"";
        if (query.IfNoneMatch is { } inm && inm.Split(',').Any(t => t.Trim() == etag || t.Trim() == "*"))
        {
            return new MediaContent(null, asset.ContentType, asset.Size, etag, null, NotModified: true);
        }

        var range = ByteRange.Parse(query.RangeHeader, asset.Size, out var unsatisfiable);
        if (unsatisfiable)
        {
            return Error.Validation("Content.RangeNotSatisfiable", $"bytes */{asset.Size}");
        }

        var stream = await storage.OpenReadAsync(asset.StorageKey, range, cancellationToken);
        return new MediaContent(stream, asset.ContentType, asset.Size, etag, range, NotModified: false);
    }
}
