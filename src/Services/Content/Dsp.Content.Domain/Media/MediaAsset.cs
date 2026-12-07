using Dsp.Platform.Domain;

namespace Dsp.Content.Domain.Media;

public enum MediaKind
{
    Video,
    Image,
}

/// <summary>An uploaded file used by portal content (videos, posters, images). Bytes live in object storage.</summary>
public sealed class MediaAsset : AggregateRoot<Guid>
{
    public const long MaxVideoBytes = 200L * 1024 * 1024;
    public const long MaxImageBytes = 10L * 1024 * 1024;

    private static readonly Dictionary<string, (MediaKind Kind, string[] Extensions)> Allowed = new(StringComparer.OrdinalIgnoreCase)
    {
        ["video/mp4"] = (MediaKind.Video, [".mp4"]),
        ["video/webm"] = (MediaKind.Video, [".webm"]),
        ["image/jpeg"] = (MediaKind.Image, [".jpg", ".jpeg"]),
        ["image/png"] = (MediaKind.Image, [".png"]),
        ["image/webp"] = (MediaKind.Image, [".webp"]),
    };

    private MediaAsset() { } // EF Core

    public MediaKind Kind { get; private set; }
    public string FileName { get; private set; } = null!;
    public string ContentType { get; private set; } = null!;
    public long Size { get; private set; }
    public string StorageKey { get; private set; } = null!;
    public string Sha256 { get; private set; } = null!;
    public DateTimeOffset UploadedAt { get; private set; }
    public string UploadedBy { get; private set; } = null!;

    /// <summary>Checks type, extension and size before anything is stored.</summary>
    public static Result<MediaKind> Validate(string fileName, string contentType, long size)
    {
        if (!Allowed.TryGetValue(contentType, out var rule)
            || !rule.Extensions.Contains(Path.GetExtension(fileName), StringComparer.OrdinalIgnoreCase))
        {
            return Invalid("Only MP4/WebM videos and JPEG/PNG/WebP images are accepted, with a matching file extension.");
        }

        var max = rule.Kind == MediaKind.Video ? MaxVideoBytes : MaxImageBytes;
        if (size <= 0 || size > max)
        {
            return Invalid($"{(rule.Kind == MediaKind.Video ? "Videos" : "Images")} must be between 1 byte and {max / 1024 / 1024} MB.");
        }

        return rule.Kind;
    }

    public static MediaAsset Create(MediaKind kind, string fileName, string contentType, long size, string sha256, string uploadedBy, DateTimeOffset now)
    {
        var id = Guid.CreateVersion7();
        return new MediaAsset
        {
            Id = id,
            Kind = kind,
            FileName = Path.GetFileName(fileName),
            ContentType = contentType.ToLowerInvariant(),
            Size = size,
            Sha256 = sha256,
            StorageKey = $"media/{id:N}{Path.GetExtension(fileName).ToLowerInvariant()}",
            UploadedAt = now,
            UploadedBy = uploadedBy,
        };
    }

    /// <summary>The address version: changes whenever the bytes do, so the address can be cached for good.</summary>
    public string Version => Sha256[..12];

    /// <summary>Renames the file as shown in the back office; the extension stays (it must match the type).</summary>
    public Result Rename(string fileName)
    {
        var typed = (fileName ?? string.Empty).Trim();
        var name = Path.GetFileNameWithoutExtension(typed).Trim();
        if (name.Length == 0 || name.Length > 200 || typed.Contains('/') || typed.Contains('\\') || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
        {
            const string message = "Give the file a name of 1 to 200 characters, without slashes.";
            return Error.Validation("Content.InvalidMediaName", message, new Dictionary<string, string[]> { ["fileName"] = [message] });
        }

        FileName = name + Path.GetExtension(FileName);
        return Result.Success();
    }

    /// <summary>
    /// Replaces the bytes with a new file of the same kind (a video stays a video), keeping the id so every slide that
    /// uses it shows the new file. Returns the storage key of the old bytes, to delete once saved.
    /// </summary>
    public Result<string> Replace(MediaKind kind, string fileName, string contentType, long size, string sha256, string replacedBy, DateTimeOffset now)
    {
        if (kind != Kind)
        {
            var message = Kind == MediaKind.Video ? "Replace a video with another video (MP4 or WebM)." : "Replace an image with another image (JPEG, PNG or WebP).";
            return Error.Validation("Content.MediaKindChanged", message, new Dictionary<string, string[]> { ["file"] = [message] });
        }

        var oldKey = StorageKey;
        FileName = Path.GetFileName(fileName);
        ContentType = contentType.ToLowerInvariant();
        Size = size;
        Sha256 = sha256;
        StorageKey = $"media/{Id:N}-{sha256[..12]}{Path.GetExtension(fileName).ToLowerInvariant()}";
        UploadedAt = now;
        UploadedBy = replacedBy;
        return oldKey;
    }

    private static Error Invalid(string message) =>
        Error.Validation("Content.InvalidMedia", message, new Dictionary<string, string[]> { ["file"] = [message] });
}
