using Dsp.Platform.Application.Security;
using System.Security.Cryptography;
using Dsp.Content.Application.Abstractions;
using Dsp.Content.Application.Slides;
using Dsp.Content.Domain.Media;
using Dsp.Platform.Application.Abstractions;
using Dsp.Platform.Application.Messaging;
using Dsp.Platform.Domain;
using Dsp.Contracts.Content;

namespace Dsp.Content.Application.Media;

internal static class MediaErrors
{
    public static Error NotFound(Guid id) => Error.NotFound("Content.MediaNotFound", $"Media '{id}' was not found.");
}

public sealed record UploadMediaCommand(string FileName, string ContentType, long Size, Stream Content) : ICommand<MediaDto>;

/// <summary>A received file after the checks: scanned, hashed and spooled to a temp file (deleted on dispose).</summary>
internal sealed class SpooledFile : IAsyncDisposable
{
    public required string Path { get; init; }
    public required long Size { get; init; }
    public required string Sha256 { get; init; }

    public ValueTask DisposeAsync()
    {
        File.Delete(Path);
        return ValueTask.CompletedTask;
    }

    /// <summary>Spools the upload (videos can be large), scans it for malware and hashes it.</summary>
    public static async Task<Result<SpooledFile>> ReceiveAsync(Stream content, string fileName, IMalwareScanner scanner, CancellationToken cancellationToken)
    {
        var temp = System.IO.Path.GetTempFileName();
        try
        {
            await using (var file = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true))
            {
                await content.CopyToAsync(file, cancellationToken);
            }

            await using (var scan = File.OpenRead(temp))
            {
                if (MalwareErrors.For(await scanner.ScanAsync(scan, fileName, cancellationToken)) is { } rejected)
                {
                    File.Delete(temp);
                    return rejected;
                }
            }

            await using var read = File.OpenRead(temp);
            var sha256 = Convert.ToHexString(await SHA256.HashDataAsync(read, cancellationToken)).ToLowerInvariant();
            return new SpooledFile { Path = temp, Size = read.Length, Sha256 = sha256 };
        }
        catch
        {
            File.Delete(temp);
            throw;
        }
    }
}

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

        var received = await SpooledFile.ReceiveAsync(c.Content, c.FileName, scanner, cancellationToken);
        if (received.IsFailure)
        {
            return received.Error;
        }

        await using var file = received.Value;
        var asset = MediaAsset.Create(kind.Value, c.FileName, c.ContentType, file.Size, file.Sha256, user.UserId, clock.GetUtcNow());
        await using (var upload = File.OpenRead(file.Path))
        {
            await storage.UploadAsync(asset.StorageKey, upload, file.Size, asset.ContentType, cancellationToken);
        }

        media.Add(asset);
        await uow.SaveChangesAsync(cancellationToken);
        return asset.ToDto();
    }
}

public sealed record MediaRenameInput(string? FileName);

public sealed record RenameMediaCommand(Guid Id, MediaRenameInput Input) : ICommand<MediaDto>;

internal sealed class RenameMediaHandler(IMediaRepository media, IUnitOfWork uow) : ICommandHandler<RenameMediaCommand, MediaDto>
{
    public async Task<Result<MediaDto>> Handle(RenameMediaCommand command, CancellationToken cancellationToken)
    {
        if (await media.GetAsync(command.Id, cancellationToken) is not { } asset)
        {
            return MediaErrors.NotFound(command.Id);
        }

        var renamed = asset.Rename(command.Input.FileName ?? string.Empty);
        if (renamed.IsFailure)
        {
            return renamed.Error;
        }

        await uow.SaveChangesAsync(cancellationToken);
        return asset.ToDto();
    }
}

/// <summary>
/// Replaces a file's bytes, keeping its id: every slide using it shows the new file (its address changes with the
/// content, so caches pick it up). The old bytes are deleted once the change is saved.
/// </summary>
public sealed record ReplaceMediaCommand(Guid Id, string FileName, string ContentType, long Size, Stream Content) : ICommand<MediaDto>;

internal sealed class ReplaceMediaHandler(
    IMediaRepository media, IHeroSlideRepository slides, IMediaStorage storage, IMalwareScanner scanner, ICurrentUser user, IUnitOfWork uow, IEventBus bus, TimeProvider clock)
    : ICommandHandler<ReplaceMediaCommand, MediaDto>
{
    public async Task<Result<MediaDto>> Handle(ReplaceMediaCommand c, CancellationToken cancellationToken)
    {
        if (await media.GetAsync(c.Id, cancellationToken) is not { } asset)
        {
            return MediaErrors.NotFound(c.Id);
        }

        var kind = MediaAsset.Validate(c.FileName, c.ContentType, c.Size);
        if (kind.IsFailure)
        {
            return kind.Error;
        }

        var received = await SpooledFile.ReceiveAsync(c.Content, c.FileName, scanner, cancellationToken);
        if (received.IsFailure)
        {
            return received.Error;
        }

        await using var file = received.Value;
        var now = clock.GetUtcNow();
        var replaced = asset.Replace(kind.Value, c.FileName, c.ContentType, file.Size, file.Sha256, user.UserId, now);
        if (replaced.IsFailure)
        {
            return replaced.Error;
        }

        await using (var upload = File.OpenRead(file.Path))
        {
            await storage.UploadAsync(asset.StorageKey, upload, file.Size, asset.ContentType, cancellationToken);
        }

        if (await slides.AnyReferencesAsync(asset.Id, cancellationToken))
        {
            await bus.PublishAsync(new HeroSlidesChanged(now), cancellationToken); // the portal's slides now point at the new address
        }

        await uow.SaveChangesAsync(cancellationToken);
        if (replaced.Value != asset.StorageKey)
        {
            await storage.DeleteAsync(replaced.Value, cancellationToken);
        }

        return asset.ToDto();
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
