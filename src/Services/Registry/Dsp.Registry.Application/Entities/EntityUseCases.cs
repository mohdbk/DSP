using Dsp.Platform.Application.Lists;
using System.Text.Json;
using Dsp.Contracts.Notifications;
using Dsp.Contracts.Registry;
using Dsp.Platform.Application.Abstractions;
using Dsp.Platform.Application.Messaging;
using Dsp.Platform.Domain;
using Dsp.Platform.Domain.Localization;
using Dsp.Registry.Application.Abstractions;
using Dsp.Registry.Domain.Entities;
using Dsp.Registry.Domain.Items;

namespace Dsp.Registry.Application.Entities;

internal static class PersonExtensions
{
    /// <summary>The signed-in person: their UAE PASS account and the Emirates ID in their token.</summary>
    public static Person Person(this ICurrentUser user) => Domain.Entities.Person.Of(user.UserId, user.EmiratesId);
}

internal static class Lookups
{
    /// <summary>The category to check for a service; a service the catalogue does not know matches no category.</summary>
    public static async Task<string?> CategoryForAsync(IServiceCategories categories, string? serviceCode, CancellationToken ct) =>
        string.IsNullOrWhiteSpace(serviceCode) ? null : await categories.CategoryOfAsync(serviceCode, ct) ?? $"unknown:{serviceCode}";

    /// <summary>Checks that every category exists (empty = all categories).</summary>
    public static async Task<Error?> CheckCategoriesAsync(IServiceCategories categories, IEnumerable<string>? values, string field, CancellationToken ct)
    {
        var requested = (values ?? []).Where(v => !string.IsNullOrWhiteSpace(v)).ToList();
        if (requested.Count == 0)
        {
            return null;
        }

        var known = await categories.AllAsync(ct);
        var unknown = requested.Where(c => !known.Contains(c)).ToList();
        return unknown.Count == 0 ? null : EntityErrors.Field(field, Message.Of("entity.unknownCategories", "These service categories do not exist: {{codes}}.", ("codes", string.Join(", ", unknown))));
    }

    public static async Task<Dictionary<string, EntityType>> TypeMapAsync(IEntityTypeRepository types, CancellationToken ct) =>
        (await types.ListAsync(ct)).ToDictionary(t => t.Id);

    /// <summary>The entity, if the signed-in person is (or was) one of its representatives; otherwise not found.</summary>
    public static async Task<RegistryEntity?> MineAsync(IEntityRepository entities, Guid id, Person person, CancellationToken ct) =>
        await entities.GetAsync(id, ct) is { } e && e.IsOrWasRepresentedBy(person) ? e : null;
}

// ---------- Citizen ----------

/// <summary>Entities the signed-in person currently represents.</summary>
public sealed record GetMyEntitiesQuery(ListRequest List) : IQuery<ListPage<EntitySummaryDto>>;

internal sealed class GetMyEntitiesHandler(IEntityRepository entities, IEntityTypeRepository types, ICurrentUser user, IListExecutor lists, IUnitOfWork uow, TimeProvider clock)
    : IQueryHandler<GetMyEntitiesQuery, ListPage<EntitySummaryDto>>
{
    public async Task<Result<ListPage<EntitySummaryDto>>> Handle(GetMyEntitiesQuery query, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var typeMap = await Lookups.TypeMapAsync(types, cancellationToken);
        var me = user.Person();
        var linked = await entities.ListForPersonAsync(me, cancellationToken);

        // The portal lists these on sign-in: links made by Emirates ID learn the person's UAE PASS account here, so they
        // receive the entity's notifications from then on.
        if (linked.Count(e => e.Recognise(me, now, user.Name)) > 0)
        {
            await uow.SaveChangesAsync(cancellationToken);
        }

        var mine = linked
            .Where(e => e.RepresentativeFor(me, now) is not null)
            .Select(e => e.ToSummary(typeMap.GetValueOrDefault(e.TypeCode), me, now))
            .ToList();
        return await lists.ExecuteAsync(mine.AsQueryable(), EntityLists.Summaries, query.List, cancellationToken);
    }
}

/// <summary>Sortable / filterable fields of entity lists.</summary>
public static class EntityLists
{
    public static readonly ListSpec<EntityTypeDto> Types = new ListSpec<EntityTypeDto>()
        .Search((q, text) => q.Where(t => t.Code.Contains(text, StringComparison.OrdinalIgnoreCase) || t.Name.Values.Values.Any(v => v.Contains(text, StringComparison.OrdinalIgnoreCase))))
        .Sort("code", t => t.Code)
        .Sort("name", t => RequestLanguage.Pick(t.Name))
        .DefaultSort("code")
        .FilterBool("isActive", t => t.IsActive)
        .FilterBool("requiresVerification", t => t.RequiresVerification)
        .FilterIn("code", t => t.Code)
        .Facet("isActive", t => t.IsActive);

    /// <summary>In-memory lists of summaries (the citizen's own entities).</summary>
    public static readonly ListSpec<EntitySummaryDto> Summaries = new ListSpec<EntitySummaryDto>()
        .Search((q, text) => q.Where(e => e.Name.Values.Values.Any(v => v.Contains(text, StringComparison.OrdinalIgnoreCase))
            || e.Identifiers.Values.Any(v => v.Contains(text, StringComparison.OrdinalIgnoreCase))))
        .Sort("name", e => RequestLanguage.Pick(e.Name))
        .Sort("type", e => e.TypeCode)
        .Sort("updatedAt", e => e.UpdatedAt)
        .DefaultSort("type", "name")
        .FilterIn("type", e => e.TypeCode)
        .FilterEnum("status", (EntitySummaryDto e) => e.Status)
        .Facet("type", e => e.TypeCode)
        .Facet("status", e => e.Status);

    public static ListSpec<RegistryEntity> Entities(IEntityRepository repository) => new ListSpec<RegistryEntity>()
        .Search(repository.Search)
        .Sort("updatedAt", e => e.UpdatedAt)
        .Sort("createdAt", e => e.CreatedAt)
        .Sort("identityKey", e => e.IdentityKey)
        .Sort("type", e => e.TypeCode)
        .Sort("status", e => e.Status)
        .DefaultSort("-updatedAt")
        .FilterIn("type", e => e.TypeCode)
        .FilterEnum("status", (RegistryEntity e) => e.Status)
        .RangeDate("createdAt", e => e.CreatedAt)
        .Facet("type", e => e.TypeCode)
        .Facet("status", e => e.Status);
}

/// <summary>An entity the signed-in person represents (404 otherwise, like applications).</summary>
public sealed record GetMyEntityQuery(Guid Id) : IQuery<EntityDto>;

internal sealed class GetMyEntityHandler(IEntityRepository entities, IEntityTypeRepository types, ICurrentUser user, TimeProvider clock)
    : IQueryHandler<GetMyEntityQuery, EntityDto>
{
    public async Task<Result<EntityDto>> Handle(GetMyEntityQuery query, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var entity = await entities.GetAsync(query.Id, cancellationToken);
        return entity is not null && entity.RepresentativeFor(user.Person(), now) is not null
            ? entity.ToDto(await types.GetAsync(entity.TypeCode, cancellationToken), user.Person(), now)
            : EntityErrors.NotFound(query.Id);
    }
}

/// <summary>Whether the signed-in person may act for the entity (optionally for one service).</summary>
public sealed record CanActForEntityQuery(Guid EntityId, string? ServiceCode) : IQuery<ActingAsDto>;

internal sealed class CanActForEntityHandler(IEntityRepository entities, IServiceCategories categories, ICurrentUser user, TimeProvider clock) : IQueryHandler<CanActForEntityQuery, ActingAsDto>
{
    public async Task<Result<ActingAsDto>> Handle(CanActForEntityQuery query, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        if (await Lookups.MineAsync(entities, query.EntityId, user.Person(), cancellationToken) is not { } entity)
        {
            return EntityErrors.NotFound(query.EntityId);
        }

        var allowed = entity.CanAct(user.Person(), await Lookups.CategoryForAsync(categories, query.ServiceCode, cancellationToken), now);
        var reason = allowed ? null : ReasonFor(entity, user.Person(), now).Format();
        return new ActingAsDto(allowed, entity.Id, entity.TypeCode, entity.Version, entity.Name, reason);
    }

    internal static Message ReasonFor(RegistryEntity entity, Person person, DateTimeOffset now) =>
        entity.Status != EntityStatus.Active ? Message.Of("entity.notActive", "This entity is not active, so you cannot apply on its behalf.")
        : entity.RepresentativeFor(person, now) is null ? Message.Of("entity.authorisationEnded", "Your authorisation for this entity has ended or is frozen.")
        : Message.Of("entity.notAuthorised", "You are not authorised for this service on behalf of this entity.");
}

public sealed record RegisterEntityCommand(string TypeCode, IReadOnlyDictionary<string, string>? Identifiers, LocalizedText Name, JsonElement? Profile)
    : ICommand<EntityDto>;

internal sealed class RegisterEntityHandler(
    IEntityRepository entities, IEntityTypeRepository types, IProfileValidator profiles, ICurrentUser user, IUnitOfWork uow, TimeProvider clock)
    : ICommandHandler<RegisterEntityCommand, EntityDto>
{
    public async Task<Result<EntityDto>> Handle(RegisterEntityCommand c, CancellationToken cancellationToken)
    {
        if (await types.GetAsync(c.TypeCode ?? string.Empty, cancellationToken) is not { } type)
        {
            return EntityErrors.TypeNotFound(c.TypeCode ?? string.Empty);
        }

        if (type.RegistrationServiceCode is { } service)
        {
            return Error.Conflict("Registry.RegisterThroughService",
                $"Entities of this type are registered through a reviewed request (service {service}) from your profile.");
        }

        var identifiers = type.NormalizeIdentifiers(c.Identifiers);
        if (identifiers.IsFailure)
        {
            return identifiers.Error;
        }

        if (await entities.ExistsAsync(type.IdentityKey(identifiers.Value), cancellationToken))
        {
            return EntityErrors.Duplicate(type.Name.Get("en"));
        }

        var profile = await profiles.ValidateAsync(type.ProfileSchema, c.Profile, cancellationToken);
        if (profile.IsFailure)
        {
            return profile.Error;
        }

        var now = clock.GetUtcNow();
        var created = RegistryEntity.Register(type, identifiers.Value, c.Name ?? LocalizedText.Empty, profile.Value, user.Person(), user.Name, now);
        if (created.IsFailure)
        {
            return created.Error;
        }

        entities.Add(created.Value);
        await uow.SaveChangesAsync(cancellationToken);
        return created.Value.ToDto(type, user.Person(), now);
    }
}

public sealed record UpdateEntityProfileCommand(Guid Id, LocalizedText Name, JsonElement? Profile) : ICommand<EntityDto>;

internal sealed class UpdateEntityProfileHandler(
    IEntityRepository entities, IEntityTypeRepository types, IProfileValidator profiles, ICurrentUser user, IUnitOfWork uow, TimeProvider clock)
    : ICommandHandler<UpdateEntityProfileCommand, EntityDto>
{
    public async Task<Result<EntityDto>> Handle(UpdateEntityProfileCommand c, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        if (await Lookups.MineAsync(entities, c.Id, user.Person(), cancellationToken) is not { } entity)
        {
            return EntityErrors.NotFound(c.Id);
        }

        entity.Recognise(user.Person(), now, user.Name);

        if (!entity.CanManage(user.Person(), now))
        {
            return EntityErrors.NotAllowed;
        }

        var type = await types.GetAsync(entity.TypeCode, cancellationToken) ?? throw new InvalidOperationException($"Entity type {entity.TypeCode} is missing.");
        var profile = await profiles.ValidateAsync(type.ProfileSchema, c.Profile, cancellationToken);
        if (profile.IsFailure)
        {
            return profile.Error;
        }

        var result = entity.UpdateProfile(c.Name ?? LocalizedText.Empty, profile.Value, user.UserId, now);
        if (result.IsFailure)
        {
            return result.Error;
        }

        await uow.SaveChangesAsync(cancellationToken);
        return entity.ToDto(type, user.Person(), now);
    }
}

public sealed record AddRepresentativeCommand(
    Guid EntityId, string EmiratesId, LocalizedText Name, string RoleCode, bool CanManageOthers,
    IReadOnlyList<string>? AllowedCategories, DateTimeOffset? ValidUntil) : ICommand<EntityDto>;

internal sealed class AddRepresentativeHandler(IEntityRepository entities, IEntityTypeRepository types, IServiceCategories categories, ICurrentUser user, IUnitOfWork uow, TimeProvider clock)
    : ICommandHandler<AddRepresentativeCommand, EntityDto>
{
    public async Task<Result<EntityDto>> Handle(AddRepresentativeCommand c, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        if (await Lookups.MineAsync(entities, c.EntityId, user.Person(), cancellationToken) is not { } entity)
        {
            return EntityErrors.NotFound(c.EntityId);
        }

        entity.Recognise(user.Person(), now, user.Name);

        if (!entity.CanManage(user.Person(), now))
        {
            return EntityErrors.NotAllowed;
        }

        if (await Lookups.CheckCategoriesAsync(categories, c.AllowedCategories, "allowedCategories", cancellationToken) is { } badCategories)
        {
            return badCategories;
        }

        var type = await types.GetAsync(entity.TypeCode, cancellationToken) ?? throw new InvalidOperationException($"Entity type {entity.TypeCode} is missing.");
        var added = entity.AddRepresentative(type, Person.ByEmiratesId(c.EmiratesId), c.Name, c.RoleCode, c.CanManageOthers, c.AllowedCategories, c.ValidUntil, user.UserId, now);
        if (added.IsFailure)
        {
            return added.Error;
        }

        await uow.SaveChangesAsync(cancellationToken);
        return entity.ToDto(type, user.Person(), now);
    }
}

public sealed record RemoveRepresentativeCommand(Guid EntityId, Guid RepresentativeId) : ICommand<EntityDto>;

internal sealed class RemoveRepresentativeHandler(IEntityRepository entities, IEntityTypeRepository types, ICurrentUser user, IUnitOfWork uow, TimeProvider clock)
    : ICommandHandler<RemoveRepresentativeCommand, EntityDto>
{
    public async Task<Result<EntityDto>> Handle(RemoveRepresentativeCommand c, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        if (await Lookups.MineAsync(entities, c.EntityId, user.Person(), cancellationToken) is not { } entity)
        {
            return EntityErrors.NotFound(c.EntityId);
        }

        entity.Recognise(user.Person(), now, user.Name);

        if (!entity.CanManage(user.Person(), now))
        {
            return EntityErrors.NotAllowed;
        }

        var removed = entity.RemoveRepresentative(c.RepresentativeId, user.UserId, now);
        if (removed.IsFailure)
        {
            return removed.Error;
        }

        await uow.SaveChangesAsync(cancellationToken);
        return entity.ToDto(await types.GetAsync(entity.TypeCode, cancellationToken), user.Person(), now);
    }
}

/// <summary>Entity types citizens can register (active only).</summary>
public sealed record GetRegistrableEntityTypesQuery : IQuery<IReadOnlyList<EntityTypeDto>>;

internal sealed class GetRegistrableEntityTypesHandler(IEntityTypeRepository types) : IQueryHandler<GetRegistrableEntityTypesQuery, IReadOnlyList<EntityTypeDto>>
{
    public async Task<Result<IReadOnlyList<EntityTypeDto>>> Handle(GetRegistrableEntityTypesQuery query, CancellationToken cancellationToken) =>
        (await types.ListAsync(cancellationToken)).Where(t => t.IsActive).OrderBy(t => t.Id).Select(t => t.ToDto()).ToList();
}

// ---------- Staff ----------

public sealed record SearchEntitiesQuery(ListRequest List) : IQuery<ListPage<EntitySummaryDto>>;

internal sealed class SearchEntitiesHandler(IEntityRepository entities, IEntityTypeRepository types, IListExecutor lists, TimeProvider clock)
    : IQueryHandler<SearchEntitiesQuery, ListPage<EntitySummaryDto>>
{
    public async Task<Result<ListPage<EntitySummaryDto>>> Handle(SearchEntitiesQuery q, CancellationToken cancellationToken)
    {
        var page = await lists.ExecuteAsync(entities.Query(), EntityLists.Entities(entities), q.List, cancellationToken);
        if (page.IsFailure)
        {
            return page.Error;
        }

        var typeMap = await Lookups.TypeMapAsync(types, cancellationToken);
        var now = clock.GetUtcNow();
        return page.Value.Map(e => e.ToSummary(typeMap.GetValueOrDefault(e.TypeCode), null, now));
    }
}

public sealed record GetEntityQuery(Guid Id) : IQuery<EntityDto>;

internal sealed class GetEntityHandler(IEntityRepository entities, IEntityTypeRepository types, TimeProvider clock) : IQueryHandler<GetEntityQuery, EntityDto>
{
    public async Task<Result<EntityDto>> Handle(GetEntityQuery query, CancellationToken cancellationToken) =>
        await entities.GetAsync(query.Id, cancellationToken) is { } e
            ? e.ToDto(await types.GetAsync(e.TypeCode, cancellationToken), null, clock.GetUtcNow())
            : EntityErrors.NotFound(query.Id);
}

public enum EntityAction
{
    Verify,
    Suspend,
    Reactivate,
    Close,
}

public sealed record EntityActionCommand(Guid Id, EntityAction Action, string? Reference) : ICommand<EntityDto>;

internal sealed class EntityActionHandler(IEntityRepository entities, IEntityTypeRepository types, ICurrentUser user, IUnitOfWork uow, TimeProvider clock)
    : ICommandHandler<EntityActionCommand, EntityDto>
{
    public async Task<Result<EntityDto>> Handle(EntityActionCommand c, CancellationToken cancellationToken)
    {
        if (await entities.GetAsync(c.Id, cancellationToken) is not { } entity)
        {
            return EntityErrors.NotFound(c.Id);
        }

        var now = clock.GetUtcNow();
        var result = c.Action switch
        {
            EntityAction.Verify => entity.Verify(c.Reference, user.UserId, now),
            EntityAction.Suspend => entity.ChangeStatus(EntityStatus.Suspended, user.UserId, now),
            EntityAction.Reactivate => entity.ChangeStatus(EntityStatus.Active, user.UserId, now),
            EntityAction.Close => entity.ChangeStatus(EntityStatus.Closed, user.UserId, now),
            _ => throw new ArgumentOutOfRangeException(nameof(c)),
        };
        if (result.IsFailure)
        {
            return result.Error;
        }

        await uow.SaveChangesAsync(cancellationToken);
        return entity.ToDto(await types.GetAsync(entity.TypeCode, cancellationToken), null, now);
    }
}

// ---------- Entity types (back office) ----------

public sealed record ListEntityTypesQuery(ListRequest List) : IQuery<ListPage<EntityTypeDto>>;

internal sealed class ListEntityTypesHandler(IEntityTypeRepository types, IListExecutor lists) : IQueryHandler<ListEntityTypesQuery, ListPage<EntityTypeDto>>
{
    private static ListSpec<EntityTypeDto> Spec => EntityLists.Types;

    public async Task<Result<ListPage<EntityTypeDto>>> Handle(ListEntityTypesQuery query, CancellationToken cancellationToken) =>
        await lists.ExecuteAsync((await types.ListAsync(cancellationToken)).Select(t => t.ToDto()).AsQueryable(), Spec, query.List, cancellationToken);
}

public sealed record UpsertEntityTypeCommand(
    string Code, LocalizedText Name, LocalizedText? Description, IReadOnlyList<EntityIdentifierDto> Identifiers, JsonElement? ProfileSchema,
    JsonElement? ProfileUiSchema, bool RequiresVerification, IReadOnlyList<EntityRoleDto> Roles, bool IsActive, string? RegistrationServiceCode = null,
    string? LookupConnectorCode = null) : ICommand<EntityTypeDto>;

internal sealed class UpsertEntityTypeHandler(IEntityTypeRepository types, IEntityRepository entities, ICurrentUser user, IUnitOfWork uow, TimeProvider clock, LanguageSettings languages)
    : ICommandHandler<UpsertEntityTypeCommand, EntityTypeDto>
{
    public async Task<Result<EntityTypeDto>> Handle(UpsertEntityTypeCommand c, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var identifiers = (c.Identifiers ?? []).Select(i => new EntityIdentifier(i.Key?.Trim() ?? string.Empty, i.Label, string.IsNullOrWhiteSpace(i.Pattern) ? null : i.Pattern, i.UpperCase)).ToList();
        var roles = (c.Roles ?? []).Select(r => new EntityRole(r.Code?.Trim() ?? string.Empty, r.Name, r.IsOwner, r.CanManageOthers, r.CanSelfRegister, r.MaxAuthorizationMonths)).ToList();
        var schema = c.ProfileSchema is { ValueKind: JsonValueKind.Object } s ? s.GetRawText() : null;
        var ui = c.ProfileUiSchema is { ValueKind: JsonValueKind.Object } u ? u.GetRawText() : null;

        EntityType type;
        if (await types.GetAsync(c.Code, cancellationToken) is { } existing)
        {
            // Identifiers make up the unique key of existing entities: once entities exist, they cannot change.
            var keysChanged = !existing.Identifiers.Select(i => i.Key).SequenceEqual(identifiers.Select(i => i.Key));
            if (keysChanged && await entities.CountOfTypeAsync(existing.Id, cancellationToken) > 0)
            {
                return EntityErrors.Field("identifiers", Message.Of("entityType.identifiersFixed", "Identifying fields cannot be added, removed or reordered once entities of this type exist."));
            }

            var removedRoles = existing.Roles.Select(r => r.Code).Except(roles.Select(r => r.Code)).ToList();
            if (removedRoles.Count > 0 && await entities.CountOfTypeAsync(existing.Id, cancellationToken) > 0)
            {
                return EntityErrors.Field("roles", Message.Of("entityType.rolesInUse", "These roles are in use and cannot be removed: {{codes}}.", ("codes", string.Join(", ", removedRoles))));
            }

            var updated = existing.Update(c.Name, c.Description, identifiers, schema, ui, c.RequiresVerification, roles, user.UserId, now, languages.RequiredCodes);
            if (updated.IsFailure)
            {
                return updated.Error;
            }

            type = existing;
        }
        else
        {
            var created = EntityType.Create((c.Code ?? string.Empty).Trim(), c.Name, c.Description, identifiers, schema, ui, c.RequiresVerification, roles, user.UserId, now, languages.RequiredCodes);
            if (created.IsFailure)
            {
                return created.Error;
            }

            type = created.Value;
            types.Add(type);
        }

        type.SetRegistrationService(c.RegistrationServiceCode, user.UserId, now);
        type.SetLookupConnector(c.LookupConnectorCode, user.UserId, now);
        type.SetActive(c.IsActive, user.UserId, now);
        await uow.SaveChangesAsync(cancellationToken);
        return type.ToDto();
    }
}

// ---------- Applicant context and notifications ----------

/// <summary>
/// Checks who an application is for, before it is submitted: the signed-in person alone, or an entity they may act for this
/// service, and optionally an existing record the person or entity holds. Answers "not allowed" with a reason rather than
/// an error, so the portal can explain it.
/// </summary>
public sealed record ResolveApplicantContextQuery(Guid? EntityId, string? ServiceCode, Guid? ItemId) : IQuery<ApplicantContextDto>;

internal sealed class ResolveApplicantContextHandler(IEntityRepository entities, IRegistryItemRepository items, IServiceCategories categories, ICurrentUser user, TimeProvider clock)
    : IQueryHandler<ResolveApplicantContextQuery, ApplicantContextDto>
{
    public async Task<Result<ApplicantContextDto>> Handle(ResolveApplicantContextQuery q, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        RegistryEntity? entity = null;
        if (q.EntityId is { } entityId)
        {
            entity = await Lookups.MineAsync(entities, entityId, user.Person(), cancellationToken);
            if (entity is null)
            {
                return Denied(Message.Of("entity.notRepresented", "This entity is not among those you represent."));
            }

            if (!entity.CanAct(user.Person(), await Lookups.CategoryForAsync(categories, q.ServiceCode, cancellationToken), now))
            {
                return Denied(CanActForEntityHandler.ReasonFor(entity, user.Person(), now));
            }
        }

        RegistryItem? item = null;
        if (q.ItemId is { } itemId)
        {
            item = await items.GetAsync(itemId, cancellationToken);
            var holderMatches = item is not null && (entity is null
                ? item.Holder.Kind == HolderKind.Person && item.Holder.Id == user.UserId
                : item.Holder.Kind == HolderKind.Entity && item.Holder.Id == entity.Id.ToString());
            if (!holderMatches)
            {
                return Denied(entity is null ? Message.Of("item.notYours", "The selected record is not held by you.") : Message.Of("item.notEntitys", "The selected record is not held by this entity."));
            }
        }

        return new ApplicantContextDto(true, null, entity?.Id, entity?.TypeCode, entity?.Version, entity?.Name, item?.Id, item?.Number, item?.TypeCode);
    }

    private static ApplicantContextDto Denied(Message reason) => new(false, reason.Format(), null, null, null, null, null, null, null, reason);
}

/// <summary>Sends a notification to each active representative of an entity (from a workflow step).</summary>
public sealed record NotifyRepresentativesCommand(NotifyOrganizationRepresentatives Request) : ICommand<int>;

internal sealed class NotifyRepresentativesHandler(IEntityRepository entities, IEventBus bus, IUnitOfWork uow, TimeProvider clock)
    : ICommandHandler<NotifyRepresentativesCommand, int>
{
    public async Task<Result<int>> Handle(NotifyRepresentativesCommand command, CancellationToken cancellationToken)
    {
        var r = command.Request;
        if (await entities.GetAsync(r.OrganizationId, cancellationToken) is not { } entity)
        {
            return EntityErrors.NotFound(r.OrganizationId);
        }

        // People added by Emirates ID who have not signed in yet have no account to notify.
        var recipients = entity.ActiveRepresentatives(clock.GetUtcNow()).Select(x => x.UserId).OfType<string>().Distinct().ToList();
        foreach (var userId in recipients)
        {
            await bus.PublishAsync(new SendNotification(Guid.NewGuid(), userId, null, null, r.Title, r.Body, r.ApplicationId, r.ReferenceNumber,
                string.IsNullOrWhiteSpace(r.NotificationType) ? "General" : r.NotificationType), cancellationToken);
        }

        await uow.SaveChangesAsync(cancellationToken);
        return recipients.Count;
    }
}
