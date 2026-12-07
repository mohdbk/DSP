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

    private static Error Invalid(string message) =>
        Error.Validation("Content.InvalidMedia", message, new Dictionary<string, string[]> { ["file"] = [message] });
}
