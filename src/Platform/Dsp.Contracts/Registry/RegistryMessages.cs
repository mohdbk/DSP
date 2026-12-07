namespace Dsp.Contracts.Registry;

// Commands sent by service workflows (issue / renew / amend / change-status steps) to the Registry module.
// Idempotent on the receiving side (keyed by CommandId).

/// <summary>
/// Issues a new registry item of <paramref name="TypeCode"/> to a holder. HolderKind: "Person" (HolderId = user id) or
/// "Entity" (HolderId = entity id; "Organization" is the original name, still accepted). <paramref name="Data"/> is a JSON object (what the item certifies).
/// </summary>
public sealed record IssueRegistryItem(
    Guid CommandId,
    string TypeCode,
    string HolderKind,
    string HolderId,
    IReadOnlyDictionary<string, string> HolderName,
    string Data,
    Guid? ApplicationId,
    DateTimeOffset RequestedAt)
{
    /// <summary>The item this one belongs to (required when the type has a parent type, e.g. a branch's licence).</summary>
    public Guid? ParentItemId { get; init; }

    /// <summary>Term in months (null = the type's default validity); at most the type's maximum term.</summary>
    public int? Months { get; init; }
}

/// <summary>Extends an item's validity (Months null = the type's default validity).</summary>
public sealed record RenewRegistryItem(Guid CommandId, Guid ItemId, int? Months, Guid? ApplicationId, DateTimeOffset RequestedAt);

/// <summary>Replaces an item's data (JSON object), e.g. after an amendment service.</summary>
public sealed record AmendRegistryItem(Guid CommandId, Guid ItemId, string Data, Guid? ApplicationId, DateTimeOffset RequestedAt);

/// <summary>Status: Suspended, Active (resume), Revoked or Cancelled.</summary>
public sealed record ChangeRegistryItemStatus(Guid CommandId, Guid ItemId, string Status, string? Note, Guid? ApplicationId, DateTimeOffset RequestedAt);

/// <summary>
/// Notifies every active representative of an organisation (in-app; email when the type allows). Title and Body are
/// { "&lt;language&gt;": "&lt;text&gt;" }.
/// </summary>
public sealed record NotifyOrganizationRepresentatives(
    Guid CommandId,
    Guid OrganizationId,
    IReadOnlyDictionary<string, string> Title,
    IReadOnlyDictionary<string, string> Body,
    string NotificationType,
    Guid? ApplicationId,
    string? ReferenceNumber,
    DateTimeOffset RequestedAt);

/// <summary>
/// Registers an entity from an approved registration application (a "register entity" workflow step). <paramref name="Data"/>
/// is the application data, by convention: { "entity": { "typeCode", "identifiers", "name", "profile" },
/// "representative": { "roleCode", "validUntil", "allowedServices" }, "termsAccepted": true }. The applicant becomes the
/// main representative in the chosen role; the entity is active (the review replaced verification).
/// </summary>
public sealed record RegisterEntityFromApplication(
    Guid CommandId,
    Guid ApplicationId,
    string ReferenceNumber,
    string ApplicantUserId,
    IReadOnlyDictionary<string, string> ApplicantName,
    string Data,
    DateTimeOffset RequestedAt)
{
    /// <summary>Lets the applicant be recognised by Emirates ID as well as by UAE PASS account.</summary>
    public string? ApplicantEmiratesId { get; init; }
}

/// <summary>
/// Changes who represents an entity, from an approved application made for it (an "add representative", "remove
/// representative" or "transfer ownership" workflow step). <paramref name="Action"/> is add, remove or transferOwnership.
/// <paramref name="Data"/> is the application data, by convention:
/// { "person": { "emiratesId": "784-…", "name": { "en", "ar" } },
///   "representative": { "roleCode", "validUntil", "allowedCategories", "canManageOthers" } } (add only).
/// <paramref name="PreviousOwnerRole"/> (transfer only): the role the previous owner keeps; null removes them.
/// Applied idempotently: running the step again changes nothing.
/// </summary>
public sealed record ChangeEntityRepresentatives(
    Guid CommandId,
    Guid EntityId,
    string Action,
    string Data,
    string? PreviousOwnerRole,
    Guid ApplicationId,
    string ReferenceNumber,
    DateTimeOffset RequestedAt);

// Events published by the Registry module.

/// <summary>A registry item was issued (e.g. for notifications, certificates, the applicant's dashboard).</summary>
public sealed record RegistryItemIssued(
    Guid ItemId,
    string TypeCode,
    string Number,
    string HolderKind,
    string HolderId,
    Guid? ApplicationId,
    DateTimeOffset IssuedAt,
    DateTimeOffset? ExpiresAt);

/// <summary>A registry item changed (Renewed, Amended, Suspended, Resumed, Revoked, Cancelled, Expired).</summary>
public sealed record RegistryItemChanged(Guid ItemId, string Number, string Action, string Status, DateTimeOffset? ExpiresAt, DateTimeOffset ChangedAt);
