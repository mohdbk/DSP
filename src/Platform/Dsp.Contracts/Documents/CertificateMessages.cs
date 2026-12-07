namespace Dsp.Contracts.Documents;

/// <summary>
/// Issue a certificate from a template (sent by a process "certificate" step, or by the Registry when a record whose type
/// has a certificate template is issued, renewed or amended). <paramref name="Data"/> is the JSON the template reads:
/// <c>{ "application": {…}, "data": {…form…}, "item": {…registry record…} }</c>. Idempotent on <paramref name="CommandId"/>.
/// </summary>
public sealed record IssueCertificate(
    Guid CommandId,
    string TemplateCode,
    Guid? ApplicationId,
    Guid? RegistryItemId,
    string? OwnerUserId,
    Guid? OrganizationId,
    IReadOnlyDictionary<string, string> HolderName,
    string Data,
    DateTimeOffset? ExpiresAt,
    DateTimeOffset RequestedAt);

/// <summary>A certificate was issued (its PDF is stored and, for an application, attached to it).</summary>
public sealed record CertificateIssued(Guid CertificateId, string Number, string TemplateCode, Guid? ApplicationId, Guid? RegistryItemId, DateTimeOffset IssuedAt);
