using System.Text.Json;
using Dsp.Platform.Domain.Localization;
using Dsp.Registry.Domain.Items;
using Dsp.Registry.Domain.Entities;

namespace Dsp.Registry.Application;

public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount);

public sealed record RepresentativeDto(
    Guid Id, string? UserId, string? EmiratesId, LocalizedText Name, string RoleCode, LocalizedText RoleName, bool IsMain, bool CanManageOthers,
    IReadOnlyList<string> AllowedCategories, DateTimeOffset? ValidUntil, DateTimeOffset? FrozenFrom, DateTimeOffset? FrozenUntil,
    bool IsActive, DateTimeOffset AddedAt);

public sealed record EntityIdentifierDto(string Key, LocalizedText Label, string? Pattern, bool UpperCase);

public sealed record EntityRoleDto(string Code, LocalizedText Name, bool IsOwner, bool CanManageOthers, bool CanSelfRegister = false, int? MaxAuthorizationMonths = null);

public sealed record EntityTypeDto(
    string Code, LocalizedText Name, LocalizedText? Description, IReadOnlyList<EntityIdentifierDto> Identifiers, JsonElement ProfileSchema,
    JsonElement ProfileUiSchema, bool RequiresVerification, IReadOnlyList<EntityRoleDto> Roles, bool IsActive)
{
    /// <summary>The hidden service citizens register this type through (reviewed), or null for direct registration.</summary>
    public string? RegistrationServiceCode { get; init; }

    /// <summary>The connector that looks entities of this type up in an external system (pre-fills the form), if any.</summary>
    public string? LookupConnectorCode { get; init; }
}

public sealed record EntitySummaryDto(
    Guid Id, string TypeCode, LocalizedText TypeName, LocalizedText Name, IReadOnlyDictionary<string, string> Identifiers, EntityStatus Status,
    int Version, string? MyRoleCode, LocalizedText? MyRoleName, bool CanManage, DateTimeOffset UpdatedAt);

public sealed record EntityDto(
    Guid Id, string TypeCode, LocalizedText TypeName, LocalizedText Name, IReadOnlyDictionary<string, string> Identifiers, JsonElement Profile,
    string? VerificationReference, EntityStatus Status, int Version, IReadOnlyList<RepresentativeDto> Representatives, bool CanManage,
    DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, string UpdatedBy)
{
    /// <summary>Whether the signed-in person is the owner (main representative): only they can transfer the entity.</summary>
    public bool IsOwner { get; init; }
}

/// <summary>Answer to "may the signed-in user act for this entity (for this service)?" — used when applying on its behalf.</summary>
public sealed record ActingAsDto(bool Allowed, Guid EntityId, string TypeCode, int Version, LocalizedText Name, string? Reason);

public sealed record RegistryItemTypeDto(
    string Code, LocalizedText Name, LocalizedText? Description, string NumberPrefix, int? ValidityMonths, HolderKinds Holders,
    IReadOnlyList<string> HolderEntityTypes, bool IsActive,
    string? ParentTypeCode, int? MaxTermMonths, IReadOnlyList<int> ReminderDays, LocalizedText? ReminderTitle, LocalizedText? ReminderBody,
    string? CertificateTemplateCode = null);

public sealed record RegistryItemSummaryDto(
    Guid Id, string TypeCode, LocalizedText TypeName, string Number, ItemHolder Holder, RegistryItemStatus Status,
    DateTimeOffset IssuedAt, DateTimeOffset? ExpiresAt, Guid? ParentItemId)
{
    /// <summary>The code the holder shares so others can check the record on the public verify page.</summary>
    public string? VerificationCode { get; init; }
}

public sealed record RegistryItemEventDto(
    RegistryItemAction Action, RegistryItemStatus Status, DateTimeOffset? ExpiresAt, DateTimeOffset At, string By, Guid? ApplicationId, string? Note);

public sealed record RegistryItemDto(
    Guid Id, string TypeCode, LocalizedText TypeName, string Number, ItemHolder Holder, RegistryItemStatus Status,
    DateTimeOffset IssuedAt, DateTimeOffset? ExpiresAt, JsonElement Data, Guid? SourceApplicationId, IReadOnlyList<RegistryItemEventDto> History)
{
    public Guid? ParentItemId { get; init; }

    /// <summary>The code the holder shares so others can check the record on the public verify page.</summary>
    public string? VerificationCode { get; init; }

    /// <summary>Items that belong to this one (e.g. a licence's branches).</summary>
    public IReadOnlyList<RegistryItemSummaryDto> Children { get; init; } = [];
}

/// <summary>
/// Who an application is made for, resolved and checked at submission: the person alone, or an organisation they may act
/// for (with its current profile version), optionally about an existing item the applicant or organisation holds.
/// </summary>
public sealed record ApplicantContextDto(
    bool Allowed, string? Reason, Guid? EntityId, string? EntityTypeCode, int? EntityVersion, LocalizedText? EntityName,
    Guid? ItemId, string? ItemNumber, string? ItemTypeCode, Dsp.Platform.Domain.Message? ReasonText = null);

internal static class RegistryMapping
{
    private static JsonElement Json(string json)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }

    public static RepresentativeDto ToDto(this Representative r, EntityType? type, DateTimeOffset now) =>
        new(r.Id, r.UserId, Person.FormatEmiratesId(r.EmiratesId), r.Name, r.RoleCode, type?.FindRole(r.RoleCode)?.Name ?? LocalizedText.Of(("en", r.RoleCode)), r.IsMain, r.CanManageOthers,
            r.AllowedCategories, r.ValidUntil, r.FrozenFrom, r.FrozenUntil, r.IsActiveAt(now), r.AddedAt);

    public static EntityTypeDto ToDto(this EntityType t) =>
        new(t.Id, t.Name, t.Description, [.. t.Identifiers.Select(i => new EntityIdentifierDto(i.Key, i.Label, i.Pattern, i.UpperCase))],
            Json(t.ProfileSchema), Json(t.ProfileUiSchema), t.RequiresVerification,
            [.. t.Roles.Select(r => new EntityRoleDto(r.Code, r.Name, r.IsOwner, r.CanManageOthers, r.CanSelfRegister, r.MaxAuthorizationMonths))], t.IsActive)
        { RegistrationServiceCode = t.RegistrationServiceCode, LookupConnectorCode = t.LookupConnectorCode };

    public static EntitySummaryDto ToSummary(this RegistryEntity e, EntityType? type, Person? person, DateTimeOffset now)
    {
        var mine = person is null ? null : e.RepresentativeFor(person, now);
        return new(e.Id, e.TypeCode, type?.Name ?? LocalizedText.Of(("en", e.TypeCode)), e.Name, e.Identifiers, e.Status, e.Version,
            mine?.RoleCode, mine is null ? null : type?.FindRole(mine.RoleCode)?.Name, person is not null && e.CanManage(person, now), e.UpdatedAt);
    }

    public static EntityDto ToDto(this RegistryEntity e, EntityType? type, Person? person, DateTimeOffset now) =>
        new(e.Id, e.TypeCode, type?.Name ?? LocalizedText.Of(("en", e.TypeCode)), e.Name, e.Identifiers, Json(e.Profile), e.VerificationReference,
            e.Status, e.Version, [.. e.Representatives.Where(r => r.RemovedAt is null).Select(r => r.ToDto(type, now))],
            person is null || e.CanManage(person, now), e.CreatedAt, e.UpdatedAt, e.UpdatedBy)
        { IsOwner = person is not null && e.MainRepresentative is { } owner && owner.Matches(person) && owner.IsActiveAt(now) };

    public static RegistryItemTypeDto ToDto(this RegistryItemType t) =>
        new(t.Id, t.Name, t.Description, t.NumberPrefix, t.ValidityMonths, t.Holders, t.HolderEntityTypes, t.IsActive, t.ParentTypeCode, t.MaxTermMonths, t.ReminderDays, t.ReminderTitle, t.ReminderBody, t.CertificateTemplateCode);

    public static RegistryItemSummaryDto ToSummary(this RegistryItem i, IReadOnlyDictionary<string, RegistryItemType> types) =>
        new(i.Id, i.TypeCode, types.GetValueOrDefault(i.TypeCode)?.Name ?? LocalizedText.Of(("en", i.TypeCode)), i.Number, i.Holder, i.Status, i.IssuedAt, i.ExpiresAt, i.ParentItemId)
        { VerificationCode = i.VerificationCode };

    public static RegistryItemDto ToDto(this RegistryItem i, RegistryItemType? type, IReadOnlyList<RegistryItemSummaryDto>? children = null)
    {
        using var data = JsonDocument.Parse(i.Data);
        return new(i.Id, i.TypeCode, type?.Name ?? LocalizedText.Of(("en", i.TypeCode)), i.Number, i.Holder, i.Status, i.IssuedAt, i.ExpiresAt,
            data.RootElement.Clone(), i.SourceApplicationId,
            [.. i.History.OrderBy(h => h.At).Select(h => new RegistryItemEventDto(h.Action, h.Status, h.ExpiresAt, h.At, h.By, h.ApplicationId, h.Note))])
        {
            ParentItemId = i.ParentItemId,
            Children = children ?? [],
            VerificationCode = i.VerificationCode,
        };
    }
}
