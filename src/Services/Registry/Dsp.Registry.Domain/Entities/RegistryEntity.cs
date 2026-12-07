using System.Text.Json;
using Dsp.Platform.Domain;
using Dsp.Platform.Domain.Localization;

namespace Dsp.Registry.Domain.Entities;

public enum EntityStatus
{
    /// <summary>Registered by a citizen; waiting for staff verification (types that require it).</summary>
    PendingVerification,
    Active,
    Suspended,
    Closed,
}

/// <summary>
/// Something people act for — an organisation, establishment, association, family file… — of an <see cref="EntityType"/>.
/// Identified by the type's identifier fields (unique within the type), described by a profile validated against the type's
/// JSON Schema, and represented by people in the type's roles. Changes to the profile create a new <see cref="Version"/> with a
/// snapshot, so applications and records keep pointing at the entity as it was at that time.
/// </summary>
public sealed class RegistryEntity : AggregateRoot<Guid>
{
    private readonly List<Representative> _representatives = [];
    private readonly List<EntitySnapshot> _snapshots = [];

    private RegistryEntity() { } // EF Core

    public string TypeCode { get; private set; } = null!;

    /// <summary>Identifier values by field key (normalised), e.g. { "tradeLicenseNumber": "CN-123", "issuingAuthority": "DED" }.</summary>
    public Dictionary<string, string> Identifiers { get; private set; } = [];

    /// <summary>Type code and identifier values; unique.</summary>
    public string IdentityKey { get; private set; } = null!;

    public LocalizedText Name { get; private set; } = null!;

    /// <summary>The profile (JSON object), validated against the type's profile schema.</summary>
    public string Profile { get; private set; } = "{}";

    /// <summary>Reference recorded by staff on verification (e.g. the National Economic Register id).</summary>
    public string? VerificationReference { get; private set; }

    public EntityStatus Status { get; private set; }
    public int Version { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public string UpdatedBy { get; private set; } = null!;

    public IReadOnlyList<Representative> Representatives => _representatives;
    public IReadOnlyList<EntitySnapshot> Snapshots => _snapshots;

    public IEnumerable<Representative> ActiveRepresentatives(DateTimeOffset now) => _representatives.Where(r => r.IsActiveAt(now));

    /// <param name="validatedProfile">Profile already validated against the type's schema by the application layer.</param>
    /// <param name="registrantRole">The role the registrant chose (default: the owner role); see <see cref="EntityType.CheckRegistrantRole"/>.</param>
    /// <param name="verificationReference">Set when the registration was already reviewed (e.g. the application reference): the entity starts active.</param>
    public static Result<RegistryEntity> Register(
        EntityType type, IReadOnlyDictionary<string, string>? identifiers, LocalizedText name, string? validatedProfile,
        Person owner, LocalizedText ownerName, DateTimeOffset now,
        EntityRole? registrantRole = null, DateTimeOffset? validUntil = null, IEnumerable<string>? allowedCategories = null, string? verificationReference = null)
    {
        if (!type.IsActive)
        {
            return Error.Conflict("Registry.EntityTypeInactive", "This kind of entity cannot be registered at the moment.");
        }

        var normalized = type.NormalizeIdentifiers(identifiers);
        if (normalized.IsFailure)
        {
            return normalized.Error;
        }

        if (name is null || name.IsEmpty)
        {
            return EntityErrors.Field("name", Messages.Required);
        }

        var entity = new RegistryEntity
        {
            Id = Guid.CreateVersion7(),
            TypeCode = type.Id,
            Identifiers = normalized.Value,
            IdentityKey = type.IdentityKey(normalized.Value),
            Name = name,
            Profile = NormalizeProfile(validatedProfile),
            Status = type.RequiresVerification && verificationReference is null ? EntityStatus.PendingVerification : EntityStatus.Active,
            VerificationReference = verificationReference,
            CreatedAt = now,
        };
        if (!owner.IsKnown)
        {
            return EntityErrors.Field("owner", Message.Of("entity.ownerUnknown", "The person registering the entity must be known."));
        }

        var actor = owner.UserId ?? owner.EmiratesId!;
        entity._representatives.Add(Representative.Create(owner, ownerName, registrantRole ?? type.OwnerRole, isMain: true,
            canManageOthers: true, allowedCategories: Clean(allowedCategories), validUntil: validUntil, actor, now));
        entity.NewVersion(actor, now);
        entity.Raise(new EntityChangedDomainEvent(entity.Id, entity.Version, now));
        return entity;
    }

    /// <summary>Whether <paramref name="person"/> may act for this entity right now, optionally for a service of <paramref name="category"/>.</summary>
    public bool CanAct(Person person, string? category, DateTimeOffset now) =>
        Status == EntityStatus.Active
        && ActiveRepresentatives(now).Any(r => r.Matches(person) && r.Allows(category));

    public bool CanManage(Person person, DateTimeOffset now) =>
        Status is EntityStatus.Active or EntityStatus.PendingVerification
        && ActiveRepresentatives(now).Any(r => r.Matches(person) && r.CanManageOthers);

    /// <summary>The person's current link to the entity (null when they do not represent it now).</summary>
    public Representative? RepresentativeFor(Person person, DateTimeOffset now) => ActiveRepresentatives(now).FirstOrDefault(r => r.Matches(person));

    /// <summary>Whether the person represents or once represented the entity (they may still see it).</summary>
    public bool IsOrWasRepresentedBy(Person person) => _representatives.Any(r => r.Matches(person));

    /// <summary>
    /// Records what the signed-in person's token says about them on their links: the UAE PASS account on a link made by
    /// Emirates ID, the Emirates ID on a link made before IDs were recorded. When that shows two current links are the same
    /// person, the owner's link (or else the oldest) is kept and the others are removed. Returns whether anything changed.
    /// </summary>
    public bool Recognise(Person person, DateTimeOffset now, LocalizedText? name = null)
    {
        if (person.UserId is null || person.EmiratesId is null)
        {
            return false;
        }

        var mine = _representatives.Where(r => r.RemovedAt is null && r.Matches(person)).ToList();
        var changed = false;
        var ordered = mine.OrderByDescending(r => r.IsMain).ThenBy(r => r.AddedAt).ToList();
        var known = name is { IsEmpty: false } ? name : ordered.Select(r => r.Name).FirstOrDefault(n => !n.IsEmpty);
        foreach (var r in ordered)
        {
            changed |= r.Complete(person, known);
        }

        foreach (var duplicate in ordered.Skip(1))
        {
            duplicate.Remove(person.UserId, now);
            changed = true;
        }

        if (changed)
        {
            Touch(person.UserId, now);
            Raise(new RepresentativesChangedDomainEvent(Id, now));
        }

        return changed;
    }

    /// <summary>The current main representative (the owner), if any.</summary>
    public Representative? MainRepresentative => _representatives.FirstOrDefault(r => r.IsMain && r.RemovedAt is null);

    /// <param name="validatedProfile">Profile already validated against the type's schema by the application layer.</param>
    public Result UpdateProfile(LocalizedText name, string? validatedProfile, string actor, DateTimeOffset now)
    {
        if (name is null || name.IsEmpty)
        {
            return EntityErrors.Field("name", Messages.Required);
        }

        if (Status == EntityStatus.Closed)
        {
            return EntityErrors.Closed;
        }

        (Name, Profile) = (name, NormalizeProfile(validatedProfile));
        NewVersion(actor, now);
        Raise(new EntityChangedDomainEvent(Id, Version, now));
        return Result.Success();
    }

    public Result<Representative> AddRepresentative(
        EntityType type, Person person, LocalizedText name, string roleCode, bool canManageOthers, IEnumerable<string>? allowedCategories,
        DateTimeOffset? validUntil, string actor, DateTimeOffset now)
    {
        if (Status == EntityStatus.Closed)
        {
            return EntityErrors.Closed;
        }

        if (type.FindRole(roleCode) is not { } role)
        {
            return EntityErrors.Field("roleCode", EntityErrors.ChooseRole(type.Roles.Select(r => r.Code)));
        }

        if (!person.IsKnown)
        {
            return EntityErrors.Field("emiratesId", Message.Of("entity.emiratesId", "Enter the person's Emirates ID (784-YYYY-NNNNNNN-C)."));
        }

        if (_representatives.Any(r => r.RemovedAt is null && r.Matches(person)))
        {
            return Error.Conflict("Registry.AlreadyRepresentative", "This person already represents the entity.");
        }

        if (validUntil is { } until && until <= now)
        {
            return EntityErrors.Field("validUntil", Message.Of("entity.untilFuture", "The authorisation must end in the future."));
        }

        var representative = Representative.Create(person, name ?? LocalizedText.Empty, role, isMain: false, canManageOthers, Clean(allowedCategories), validUntil, actor, now);
        _representatives.Add(representative);
        Touch(actor, now);
        Raise(new RepresentativesChangedDomainEvent(Id, now));
        return representative;
    }

    public Result RemoveRepresentative(Guid representativeId, string actor, DateTimeOffset now)
    {
        if (_representatives.FirstOrDefault(r => r.Id == representativeId && r.RemovedAt is null) is not { } representative)
        {
            return Error.NotFound("Registry.RepresentativeNotFound", "Representative not found.");
        }

        if (representative.IsMain)
        {
            return Error.Conflict("Registry.MainRepresentative", "The main representative cannot be removed; transfer the role first.");
        }

        representative.Remove(actor, now);
        Touch(actor, now);
        Raise(new RepresentativesChangedDomainEvent(Id, now));
        return Result.Success();
    }

    /// <summary>Removes the person's link (e.g. a "remove representative" workflow step). The owner cannot be removed this way.</summary>
    public Result RemoveRepresentative(Person person, string actor, DateTimeOffset now) =>
        _representatives.FirstOrDefault(r => r.RemovedAt is null && r.Matches(person)) is { } representative
            ? RemoveRepresentative(representative.Id, actor, now)
            : Error.NotFound("Registry.RepresentativeNotFound", "This person does not represent the entity.");

    /// <summary>
    /// Makes <paramref name="to"/> the owner (main representative, in the type's owner role, with no limits). A current
    /// representative is promoted; anyone else is added. The previous owner stays in <paramref name="previousOwnerRole"/>,
    /// or is removed when it is null.
    /// </summary>
    public Result TransferOwnership(EntityType type, Person to, LocalizedText name, string? previousOwnerRole, string actor, DateTimeOffset now)
    {
        if (Status == EntityStatus.Closed)
        {
            return EntityErrors.Closed;
        }

        if (!to.IsKnown)
        {
            return EntityErrors.Field("emiratesId", Message.Of("entity.newOwnerEmiratesId", "Enter the new owner's Emirates ID (784-YYYY-NNNNNNN-C)."));
        }

        var current = MainRepresentative;
        if (current is not null && current.Matches(to))
        {
            return Error.Conflict("Registry.AlreadyOwner", "This person already owns the entity.");
        }

        EntityRole? keepAs = null;
        if (previousOwnerRole is not null && (keepAs = type.FindRole(previousOwnerRole)) is null)
        {
            return EntityErrors.Field("previousOwnerRole", EntityErrors.ChooseRole(type.Roles.Select(r => r.Code)));
        }

        if (keepAs is { IsOwner: true })
        {
            return EntityErrors.Field("previousOwnerRole", Message.Of("entity.previousOwnerRole", "The previous owner cannot keep an owner role. Choose another role, or remove them."));
        }

        if (_representatives.FirstOrDefault(r => r.RemovedAt is null && r.Matches(to)) is { } existing)
        {
            existing.MakeOwner(type.OwnerRole, to, name);
        }
        else
        {
            _representatives.Add(Representative.Create(to, name ?? LocalizedText.Empty, type.OwnerRole, isMain: true, canManageOthers: true, [], validUntil: null, actor, now));
        }

        if (current is not null)
        {
            if (keepAs is null)
            {
                current.Remove(actor, now);
            }
            else
            {
                current.StepDown(keepAs);
            }
        }

        Touch(actor, now);
        Raise(new RepresentativesChangedDomainEvent(Id, now));
        Raise(new OwnershipTransferredDomainEvent(Id, current?.Id, now));
        return Result.Success();
    }

    public Result FreezeRepresentative(Guid representativeId, DateTimeOffset from, DateTimeOffset? until, string actor, DateTimeOffset now)
    {
        if (_representatives.FirstOrDefault(r => r.Id == representativeId && r.RemovedAt is null) is not { } representative)
        {
            return Error.NotFound("Registry.RepresentativeNotFound", "Representative not found.");
        }

        if (until is { } u && u <= from)
        {
            return EntityErrors.Field("frozenUntil", Message.Of("entity.freezeEnd", "The freeze must end after it starts."));
        }

        representative.Freeze(from, until);
        Touch(actor, now);
        Raise(new RepresentativesChangedDomainEvent(Id, now));
        return Result.Success();
    }

    // ---- staff actions

    public Result Verify(string? reference, string actor, DateTimeOffset now)
    {
        if (Status != EntityStatus.PendingVerification)
        {
            return Error.Conflict("Registry.NotPending", "Only entities pending verification can be verified.");
        }

        (Status, VerificationReference) = (EntityStatus.Active, string.IsNullOrWhiteSpace(reference) ? VerificationReference : reference.Trim());
        NewVersion(actor, now);
        Raise(new EntityChangedDomainEvent(Id, Version, now));
        return Result.Success();
    }

    public Result ChangeStatus(EntityStatus status, string actor, DateTimeOffset now)
    {
        if (Status == EntityStatus.Closed || status == EntityStatus.PendingVerification)
        {
            return Error.Conflict("Registry.StatusChange", $"An entity cannot move from {Status} to {status}.");
        }

        Status = status;
        NewVersion(actor, now);
        Raise(new EntityChangedDomainEvent(Id, Version, now));
        return Result.Success();
    }

    private void NewVersion(string actor, DateTimeOffset now)
    {
        Version++;
        _snapshots.Add(new EntitySnapshot(Id, Version, Name, new Dictionary<string, string>(Identifiers), Profile, VerificationReference, Status, now, actor));
        Touch(actor, now);
    }

    private void Touch(string actor, DateTimeOffset now) => (UpdatedAt, UpdatedBy) = (now, actor);

    private static string NormalizeProfile(string? json) =>
        string.IsNullOrWhiteSpace(json) ? "{}" : EntityType.IsJsonObject(json) ? json.Trim() : throw new ArgumentException("The profile must be a JSON object.", nameof(json));

    private static List<string> Clean(IEnumerable<string>? values) =>
        [.. (values ?? []).Where(v => !string.IsNullOrWhiteSpace(v)).Select(v => v.Trim()).Distinct(StringComparer.OrdinalIgnoreCase)];
}

/// <summary>A person's link to an entity, in one of the entity type's roles, with its limits: services, validity of the authorisation letter, freeze.</summary>
public sealed class Representative
{
    private Representative() { } // EF Core

    public Guid Id { get; private set; }

    /// <summary>The person's UAE PASS account, once known (null for someone added by Emirates ID who has not signed in yet).</summary>
    public string? UserId { get; private set; }

    /// <summary>15 digits, no dashes; null for links made before Emirates IDs were recorded.</summary>
    public string? EmiratesId { get; private set; }

    public LocalizedText Name { get; private set; } = null!;
    /// <summary>Role code from the entity type (e.g. owner, authorized-signatory, delegate).</summary>
    public string RoleCode { get; private set; } = null!;

    /// <summary>The main representative (one per entity: the person who registered it, until transferred).</summary>
    public bool IsMain { get; private set; }

    public bool CanManageOthers { get; private set; }

    /// <summary>Service categories (catalogue topics, e.g. "trademarks") this person may apply in for the entity; empty = all categories.</summary>
    public List<string> AllowedCategories { get; private set; } = [];

    /// <summary>End of the authorisation (e.g. authorisation letter expiry); null = no end.</summary>
    public DateTimeOffset? ValidUntil { get; private set; }

    public DateTimeOffset? FrozenFrom { get; private set; }
    public DateTimeOffset? FrozenUntil { get; private set; }
    public DateTimeOffset AddedAt { get; private set; }
    public string AddedBy { get; private set; } = null!;
    public DateTimeOffset? RemovedAt { get; private set; }

    internal static Representative Create(Person person, LocalizedText name, EntityRole role, bool isMain, bool canManageOthers,
        List<string> allowedCategories, DateTimeOffset? validUntil, string actor, DateTimeOffset now) => new()
    {
        Id = Guid.CreateVersion7(),
        UserId = person.UserId,
        EmiratesId = person.EmiratesId,
        Name = name,
        RoleCode = role.Code,
        IsMain = isMain,
        CanManageOthers = canManageOthers || role.CanManageOthers,
        AllowedCategories = allowedCategories,
        ValidUntil = validUntil,
        AddedAt = now,
        AddedBy = actor,
    };

    /// <summary>The same person: same UAE PASS account, or same Emirates ID.</summary>
    public bool Matches(Person person) =>
        (UserId is not null && UserId == person.UserId) || (EmiratesId is not null && EmiratesId == person.EmiratesId);

    public bool IsFrozenAt(DateTimeOffset now) => FrozenFrom is { } from && from <= now && (FrozenUntil is null || now < FrozenUntil);

    public bool IsActiveAt(DateTimeOffset now) => RemovedAt is null && (ValidUntil is null || now < ValidUntil) && !IsFrozenAt(now);

    public bool Allows(string? category) =>
        AllowedCategories.Count == 0 || category is null || AllowedCategories.Contains(category, StringComparer.OrdinalIgnoreCase);

    internal void Remove(string actor, DateTimeOffset now) => (RemovedAt, IsMain) = (now, false);

    /// <summary>Becomes the owner: owner role, may manage others, every category, no end date, no freeze.</summary>
    internal void MakeOwner(EntityRole ownerRole, Person person, LocalizedText name)
    {
        (IsMain, RoleCode, CanManageOthers) = (true, ownerRole.Code, true);
        AllowedCategories = [];
        (ValidUntil, FrozenFrom, FrozenUntil) = (null, null, null);
        UserId ??= person.UserId;
        EmiratesId ??= person.EmiratesId;
        if (Name.IsEmpty && name is { IsEmpty: false })
        {
            Name = name;
        }
    }

    /// <summary>Fills what the link lacks: the account, the Emirates ID, and the name when it has none.</summary>
    internal bool Complete(Person person, LocalizedText? name)
    {
        var before = (UserId, EmiratesId, Name);
        UserId ??= person.UserId;
        EmiratesId ??= person.EmiratesId;
        if ((Name is null || Name.IsEmpty) && name is { IsEmpty: false })
        {
            Name = name;
        }

        return before != (UserId, EmiratesId, Name);
    }

    /// <summary>The previous owner, kept in another role.</summary>
    internal void StepDown(EntityRole role) => (IsMain, RoleCode, CanManageOthers) = (false, role.Code, role.CanManageOthers);

    internal void Freeze(DateTimeOffset from, DateTimeOffset? until) => (FrozenFrom, FrozenUntil) = (from, until);
}

/// <summary>The entity as it was at <see cref="Version"/> (applications and records reference versions).</summary>
public sealed record EntitySnapshot(
    Guid EntityId,
    int Version,
    LocalizedText Name,
    Dictionary<string, string> Identifiers,
    string Profile,
    string? VerificationReference,
    EntityStatus Status,
    DateTimeOffset CreatedAt,
    string CreatedBy);

public sealed record EntityChangedDomainEvent(Guid EntityId, int Version, DateTimeOffset OccurredAt) : DomainEvent(OccurredAt);

public sealed record RepresentativesChangedDomainEvent(Guid EntityId, DateTimeOffset OccurredAt) : DomainEvent(OccurredAt);

public sealed record OwnershipTransferredDomainEvent(Guid EntityId, Guid? PreviousOwnerId, DateTimeOffset OccurredAt) : DomainEvent(OccurredAt);

public static class EntityErrors
{
    public static readonly Error Closed = Error.Conflict("Registry.EntityClosed", "The entity is closed.");

    public static readonly Error NotAllowed = Error.Forbidden("Registry.NotAllowed", "You cannot manage this entity.");

    public static Error NotFound(Guid id) => Error.NotFound("Registry.EntityNotFound", $"Entity {id} was not found.");

    public static Error TypeNotFound(string code) => Error.NotFound("Registry.EntityTypeNotFound", $"Entity type '{code}' was not found.");

    public static Error Duplicate(string typeName) =>
        Error.Conflict("Registry.EntityExists", $"A {typeName} with these identifiers is already registered.");

    public static Error Field(string field, Message message) => Error.Invalid("Registry.Invalid", field, message);

    public static Message ChooseRole(IEnumerable<string> codes) =>
        Message.Of("entity.chooseRole", "Choose one of these roles: {{roles}}.", ("roles", string.Join(", ", codes)));
}
