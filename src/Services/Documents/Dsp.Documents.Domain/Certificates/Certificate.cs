using Dsp.Platform.Domain;
using Dsp.Platform.Domain.Localization;

namespace Dsp.Documents.Domain.Certificates;

public enum CertificateStatus
{
    Valid,
    Suspended,
    Expired,
    Revoked,

    /// <summary>Replaced by a newer certificate for the same record (after a renewal or amendment).</summary>
    Superseded,
}

/// <summary>
/// An issued certificate: number, public verification code, the data it was made from (snapshot) and the rendered
/// layout, the PDF in object storage, and a status that follows its registry record (suspended, revoked, expired).
/// </summary>
public sealed class Certificate : AggregateRoot<Guid>
{

    private Certificate() { } // EF Core

    /// <summary>The issuing command (idempotency: a redelivered command does not issue twice).</summary>
    public Guid CommandId { get; private set; }

    public string Number { get; private set; } = null!;
    public string VerificationCode { get; private set; } = null!;
    public string TemplateCode { get; private set; } = null!;
    public int TemplateVersion { get; private set; }
    public LocalizedText Title { get; private set; } = null!;
    public LocalizedText HolderName { get; private set; } = null!;
    public Guid? ApplicationId { get; private set; }
    public Guid? RegistryItemId { get; private set; }

    /// <summary>The citizen it belongs to (personal), or null for an organisation's certificate.</summary>
    public string? OwnerUserId { get; private set; }

    public Guid? OrganizationId { get; private set; }
    public string Data { get; private set; } = "{}";
    public string Html { get; private set; } = null!;
    public string StorageKey { get; private set; } = null!;
    public DateTimeOffset IssuedAt { get; private set; }
    public DateTimeOffset? ExpiresAt { get; private set; }
    public CertificateStatus Status { get; private set; }
    public string? StatusReason { get; private set; }
    public DateTimeOffset? StatusChangedAt { get; private set; }

    public static string NewVerificationCode() => VerificationCodes.New();

    public static Certificate Issue(Guid id, Guid commandId, string number, string verificationCode, CertificateTemplate template, LocalizedText holderName,
        Guid? applicationId, Guid? registryItemId, string? ownerUserId, Guid? organizationId, string data, string html, string storageKey,
        DateTimeOffset? expiresAt, DateTimeOffset now) => new()
    {
        Id = id,
        CommandId = commandId,
        Number = number,
        VerificationCode = verificationCode,
        TemplateCode = template.Id,
        TemplateVersion = template.Version,
        Title = template.Name,
        HolderName = holderName,
        ApplicationId = applicationId,
        RegistryItemId = registryItemId,
        OwnerUserId = ownerUserId,
        OrganizationId = organizationId,
        Data = data,
        Html = html,
        StorageKey = storageKey,
        IssuedAt = now,
        ExpiresAt = expiresAt,
        Status = CertificateStatus.Valid,
    };

    /// <summary>Changes the status; a revoked or superseded certificate stays so.</summary>
    public Result SetStatus(CertificateStatus status, string? reason, DateTimeOffset now)
    {
        if (Status is CertificateStatus.Revoked or CertificateStatus.Superseded && status != Status)
        {
            return Error.Conflict("Certificates.Final", $"The certificate is {Status.ToString().ToLowerInvariant()} and cannot change.");
        }

        if (status == Status)
        {
            return Result.Success();
        }

        (Status, StatusReason, StatusChangedAt) = (status, string.IsNullOrWhiteSpace(reason) ? null : reason.Trim(), now);
        return Result.Success();
    }

    /// <summary>A valid certificate whose expiry has passed shows as expired.</summary>
    public CertificateStatus EffectiveStatus(DateTimeOffset now) =>
        Status == CertificateStatus.Valid && ExpiresAt is { } expires && expires <= now ? CertificateStatus.Expired : Status;
}
