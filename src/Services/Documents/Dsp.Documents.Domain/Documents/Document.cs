using Dsp.Platform.Domain;
using Dsp.Platform.Domain.Localization;

namespace Dsp.Documents.Domain.Documents;

/// <summary>A supporting document attached to an application. The bytes live in object storage; this is the metadata.</summary>
public sealed class Document : AggregateRoot<Guid>
{
    public const long MaxSizeBytes = 10 * 1024 * 1024;

    public static readonly IReadOnlyDictionary<string, string[]> AllowedTypes = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
    {
        ["application/pdf"] = [".pdf"],
        ["image/jpeg"] = [".jpg", ".jpeg"],
        ["image/png"] = [".png"],
    };

    private Document() { } // EF Core

    public Guid ApplicationId { get; private set; }
    public string OwnerId { get; private set; } = null!;
    public string DocumentType { get; private set; } = null!;
    /// <summary>Display name of the document type per language (copied from the service document at upload).</summary>
    public LocalizedText DocumentTypeName { get; private set; } = LocalizedText.Empty;
    public string FileName { get; private set; } = null!;
    public string ContentType { get; private set; } = null!;
    public long Size { get; private set; }
    public string StorageKey { get; private set; } = null!;
    public string Sha256 { get; private set; } = null!;
    public DateTimeOffset UploadedAt { get; private set; }

    public static Result Validate(string fileName, string contentType, long size)
    {
        if (size is <= 0 or > MaxSizeBytes)
        {
            return Error.Validation("Documents.InvalidSize", $"Files must be between 1 byte and {MaxSizeBytes / 1024 / 1024} MB.",
                new Dictionary<string, string[]> { ["file"] = ["The file is empty or too large."] });
        }

        var extension = Path.GetExtension(fileName);
        if (!AllowedTypes.TryGetValue(contentType, out var extensions) || !extensions.Contains(extension, StringComparer.OrdinalIgnoreCase))
        {
            return Error.Validation("Documents.InvalidType", "Only PDF, JPEG and PNG files are accepted.",
                new Dictionary<string, string[]> { ["file"] = ["Only PDF, JPEG and PNG files are accepted."] });
        }

        return Result.Success();
    }

    public static Document Create(
        Guid applicationId, string ownerId, string documentType, LocalizedText documentTypeName,
        string fileName, string contentType, long size, string sha256, DateTimeOffset now)
    {
        var id = Guid.CreateVersion7();
        return new Document
        {
            Id = id,
            ApplicationId = applicationId,
            OwnerId = ownerId,
            DocumentType = documentType,
            DocumentTypeName = documentTypeName,
            FileName = Path.GetFileName(fileName), // strip any client-supplied path
            ContentType = contentType.ToLowerInvariant(),
            Size = size,
            Sha256 = sha256,
            StorageKey = $"applications/{applicationId:N}/{id:N}{Path.GetExtension(fileName).ToLowerInvariant()}",
            UploadedAt = now,
        };
    }
}

/// <summary>
/// Local read model: who owns which application (from Applications.ApplicationSubmitted) — the applicant, or for an
/// application made on behalf of an organisation, that organisation (its representatives) for the service applied for.
/// </summary>
public sealed class ApplicationOwnership
{
    private ApplicationOwnership() { }

    public ApplicationOwnership(Guid applicationId, string ownerId, Guid? organizationId = null, string? serviceCode = null) =>
        (ApplicationId, OwnerId, OrganizationId, ServiceCode) = (applicationId, ownerId, organizationId, serviceCode);

    public Guid ApplicationId { get; private set; }
    public string OwnerId { get; private set; } = null!;
    public Guid? OrganizationId { get; private set; }
    public string? ServiceCode { get; private set; }
}
