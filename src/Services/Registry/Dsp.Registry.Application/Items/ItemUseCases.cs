using Dsp.Platform.Application.Lists;
using Dsp.Contracts.Registry;
using Dsp.Platform.Application.Abstractions;
using Dsp.Platform.Application.Messaging;
using Dsp.Platform.Domain;
using Dsp.Platform.Domain.Localization;
using Dsp.Registry.Application.Abstractions;
using Dsp.Registry.Application.Entities;
using Dsp.Registry.Domain.Items;
using Dsp.Registry.Domain.Entities;

namespace Dsp.Registry.Application.Items;

// ---------- Citizen ----------

/// <summary>Items held by the signed-in person or by organisations they represent.</summary>
public sealed record GetMyItemsQuery(ListRequest List) : IQuery<ListPage<RegistryItemSummaryDto>>;

internal sealed class GetMyItemsHandler(IRegistryItemRepository items, IRegistryItemTypeRepository types, IEntityRepository entities, ICurrentUser user, IListExecutor lists, TimeProvider clock)
    : IQueryHandler<GetMyItemsQuery, ListPage<RegistryItemSummaryDto>>
{
    public async Task<Result<ListPage<RegistryItemSummaryDto>>> Handle(GetMyItemsQuery query, CancellationToken cancellationToken)
    {
        var orgIds = await MyEntities.IdsAsync(entities, user.Person(), clock.GetUtcNow(), cancellationToken);
        var typeMap = (await types.ListAsync(cancellationToken)).ToDictionary(t => t.Id);
        var mine = (await items.ListForHoldersAsync(user.UserId, orgIds, cancellationToken)).Select(i => i.ToSummary(typeMap)).ToList();
        return await lists.ExecuteAsync(mine.AsQueryable(), ItemLists.Summaries, query.List, cancellationToken);
    }
}

/// <summary>Sortable / filterable fields of record lists.</summary>
public static class ItemLists
{
    public static readonly ListSpec<RegistryItemSummaryDto> Summaries = new ListSpec<RegistryItemSummaryDto>()
        .Search((q, text) => q.Where(i => i.Number.Contains(text, StringComparison.OrdinalIgnoreCase)
            || i.TypeName.Values.Values.Any(v => v.Contains(text, StringComparison.OrdinalIgnoreCase))
            || i.Holder.Name.Values.Values.Any(v => v.Contains(text, StringComparison.OrdinalIgnoreCase))))
        .Sort("issuedAt", i => i.IssuedAt)
        .Sort("expiresAt", i => i.ExpiresAt ?? DateTimeOffset.MaxValue)
        .Sort("number", i => i.Number)
        .DefaultSort("-issuedAt")
        .FilterIn("type", i => i.TypeCode)
        .FilterEnum("status", (RegistryItemSummaryDto i) => i.Status)
        .Facet("type", i => i.TypeCode)
        .Facet("status", i => i.Status);

    public static ListSpec<RegistryItem> Items(IRegistryItemRepository repository) => new ListSpec<RegistryItem>()
        .Search(repository.Search)
        .Sort("issuedAt", i => i.IssuedAt)
        .Sort("expiresAt", i => i.ExpiresAt ?? DateTimeOffset.MaxValue)
        .Sort("number", i => i.Number)
        .Sort("status", i => i.Status)
        .Sort("type", i => i.TypeCode)
        .DefaultSort("-issuedAt")
        .FilterIn("type", i => i.TypeCode)
        .FilterEnum("status", (RegistryItem i) => i.Status)
        .FilterIn("holderId", i => i.Holder.Id)
        .RangeDate("issuedAt", i => i.IssuedAt)
        .RangeDate("expiresAt", i => i.ExpiresAt)
        .Facet("type", i => i.TypeCode)
        .Facet("status", i => i.Status);
}

public sealed record GetMyItemQuery(Guid Id) : IQuery<RegistryItemDto>;

internal sealed class GetMyItemHandler(IRegistryItemRepository items, IRegistryItemTypeRepository types, IEntityRepository entities, ICurrentUser user, TimeProvider clock)
    : IQueryHandler<GetMyItemQuery, RegistryItemDto>
{
    public async Task<Result<RegistryItemDto>> Handle(GetMyItemQuery query, CancellationToken cancellationToken)
    {
        if (await items.GetAsync(query.Id, cancellationToken) is not { } item)
        {
            return RegistryItemErrors.NotFound(query.Id);
        }

        var mine = item.Holder.Kind == HolderKind.Person
            ? item.Holder.Id == user.UserId
            : (await MyEntities.IdsAsync(entities, user.Person(), clock.GetUtcNow(), cancellationToken)).Any(id => id.ToString() == item.Holder.Id);
        return mine ? await ItemDetails.LoadAsync(item, items, types, cancellationToken) : RegistryItemErrors.NotFound(query.Id);
    }
}

internal static class ItemDetails
{
    public static async Task<RegistryItemDto> LoadAsync(RegistryItem item, IRegistryItemRepository items, IRegistryItemTypeRepository types, CancellationToken ct)
    {
        var typeMap = (await types.ListAsync(ct)).ToDictionary(t => t.Id);
        var children = (await items.ListChildrenAsync(item.Id, ct)).Select(c => c.ToSummary(typeMap)).ToList();
        return item.ToDto(typeMap.GetValueOrDefault(item.TypeCode), children);
    }
}

internal static class MyEntities
{
    public static async Task<IReadOnlyCollection<Guid>> IdsAsync(IEntityRepository entities, Person person, DateTimeOffset now, CancellationToken ct) =>
        [.. (await entities.ListForPersonAsync(person, ct)).Where(o => o.RepresentativeFor(person, now) is not null).Select(o => o.Id)];
}

// ---------- Staff ----------

public sealed record SearchItemsQuery(ListRequest List) : IQuery<ListPage<RegistryItemSummaryDto>>;

internal sealed class SearchItemsHandler(IRegistryItemRepository items, IRegistryItemTypeRepository types, IListExecutor lists) : IQueryHandler<SearchItemsQuery, ListPage<RegistryItemSummaryDto>>
{
    public async Task<Result<ListPage<RegistryItemSummaryDto>>> Handle(SearchItemsQuery q, CancellationToken cancellationToken)
    {
        var page = await lists.ExecuteAsync(items.Query(), ItemLists.Items(items), q.List, cancellationToken);
        if (page.IsFailure)
        {
            return page.Error;
        }

        var typeMap = (await types.ListAsync(cancellationToken)).ToDictionary(t => t.Id);
        return page.Value.Map(i => i.ToSummary(typeMap));
    }
}

public sealed record GetItemQuery(Guid Id) : IQuery<RegistryItemDto>;

internal sealed class GetItemHandler(IRegistryItemRepository items, IRegistryItemTypeRepository types) : IQueryHandler<GetItemQuery, RegistryItemDto>
{
    public async Task<Result<RegistryItemDto>> Handle(GetItemQuery query, CancellationToken cancellationToken) =>
        await items.GetAsync(query.Id, cancellationToken) is { } item
            ? await ItemDetails.LoadAsync(item, items, types, cancellationToken)
            : RegistryItemErrors.NotFound(query.Id);
}

public sealed record ChangeItemStatusCommand(Guid Id, RegistryItemStatus Status, string? Note) : ICommand<RegistryItemDto>;

internal sealed class ChangeItemStatusHandler(IRegistryItemRepository items, IRegistryItemTypeRepository types, ICurrentUser user, IUnitOfWork uow, TimeProvider clock)
    : ICommandHandler<ChangeItemStatusCommand, RegistryItemDto>
{
    public async Task<Result<RegistryItemDto>> Handle(ChangeItemStatusCommand c, CancellationToken cancellationToken)
    {
        if (await items.GetAsync(c.Id, cancellationToken) is not { } item)
        {
            return RegistryItemErrors.NotFound(c.Id);
        }

        var result = item.ChangeStatus(c.Status, c.Note, null, user.UserId, clock.GetUtcNow());
        if (result.IsFailure)
        {
            return result.Error;
        }

        await uow.SaveChangesAsync(cancellationToken);
        return item.ToDto(await types.GetAsync(item.TypeCode, cancellationToken));
    }
}

// ---------- Item types ----------

public sealed record ListItemTypesQuery(ListRequest List) : IQuery<ListPage<RegistryItemTypeDto>>;

internal sealed class ListItemTypesHandler(IRegistryItemTypeRepository types, IListExecutor lists) : IQueryHandler<ListItemTypesQuery, ListPage<RegistryItemTypeDto>>
{
    private static readonly ListSpec<RegistryItemTypeDto> Spec = new ListSpec<RegistryItemTypeDto>()
        .Search((q, text) => q.Where(t => t.Code.Contains(text, StringComparison.OrdinalIgnoreCase) || t.NumberPrefix.Contains(text, StringComparison.OrdinalIgnoreCase)
            || t.Name.Values.Values.Any(v => v.Contains(text, StringComparison.OrdinalIgnoreCase))))
        .Sort("code", t => t.Code)
        .Sort("name", t => RequestLanguage.Pick(t.Name))
        .Sort("numberPrefix", t => t.NumberPrefix)
        .DefaultSort("code")
        .FilterBool("isActive", t => t.IsActive)
        .FilterIn("parentTypeCode", t => t.ParentTypeCode)
        .FilterBool("hasCertificate", t => t.CertificateTemplateCode != null)
        .FilterIn("certificateTemplateCode", t => t.CertificateTemplateCode)
        .Facet("isActive", t => t.IsActive);

    public async Task<Result<ListPage<RegistryItemTypeDto>>> Handle(ListItemTypesQuery query, CancellationToken cancellationToken) =>
        await lists.ExecuteAsync((await types.ListAsync(cancellationToken)).Select(t => t.ToDto()).AsQueryable(), Spec, query.List, cancellationToken);
}

public sealed record UpsertItemTypeCommand(
    string Code, LocalizedText Name, LocalizedText? Description, string NumberPrefix, int? ValidityMonths, HolderKinds Holders, bool IsActive,
    string? ParentTypeCode = null, int? MaxTermMonths = null,
    IReadOnlyList<int>? ReminderDays = null, LocalizedText? ReminderTitle = null, LocalizedText? ReminderBody = null,
    IReadOnlyList<string>? HolderEntityTypes = null, string? CertificateTemplateCode = null) : ICommand<RegistryItemTypeDto>;

internal sealed class UpsertItemTypeHandler(IRegistryItemTypeRepository types, ICurrentUser user, IUnitOfWork uow, TimeProvider clock, LanguageSettings languages)
    : ICommandHandler<UpsertItemTypeCommand, RegistryItemTypeDto>
{
    public async Task<Result<RegistryItemTypeDto>> Handle(UpsertItemTypeCommand c, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var prefix = (c.NumberPrefix ?? string.Empty).Trim().ToUpperInvariant();

        // Numbers (PREFIX-YEAR-SEQUENCE) are unique across all records, so two types may not share a prefix:
        // refuse it here instead of failing later when a record is issued.
        if ((await types.ListAsync(cancellationToken)).FirstOrDefault(t => t.Id != c.Code && string.Equals(t.NumberPrefix, prefix, StringComparison.OrdinalIgnoreCase)) is { } clash)
        {
            return Error.Invalid("Registry.DuplicatePrefix", "numberPrefix", Message.Of("itemType.prefixTaken", "{{prefix}} is already used by {{type}}.", ("prefix", prefix), ("type", clash.Id)));
        }

        RegistryItemType type;
        if (await types.GetAsync(c.Code, cancellationToken) is { } existing)
        {
            existing.SetMaxTerm(null, user.UserId, now); // re-applied below, so validity and maximum can change together
            var updated = existing.Update(c.Name ?? LocalizedText.Empty, c.Description, prefix, c.ValidityMonths, c.Holders, user.UserId, now, languages.RequiredCodes);
            if (updated.IsFailure)
            {
                return updated.Error;
            }

            type = existing;
        }
        else
        {
            var created = RegistryItemType.Create((c.Code ?? string.Empty).Trim(), c.Name ?? LocalizedText.Empty, c.Description, prefix, c.ValidityMonths, c.Holders, user.UserId, now, languages.RequiredCodes);
            if (created.IsFailure)
            {
                return created.Error;
            }

            type = created.Value;
            types.Add(type);
        }

        if (!string.IsNullOrWhiteSpace(c.ParentTypeCode) && await types.GetAsync(c.ParentTypeCode.Trim(), cancellationToken) is null)
        {
            return RegistryItemErrors.TypeNotFound(c.ParentTypeCode);
        }

        var parent = type.SetParentType(c.ParentTypeCode, user.UserId, now);
        if (parent.IsFailure)
        {
            return parent.Error;
        }

        var maxTerm = type.SetMaxTerm(c.MaxTermMonths, user.UserId, now);
        if (maxTerm.IsFailure)
        {
            return maxTerm.Error;
        }

        var reminders = type.SetReminders(c.ReminderDays, c.ReminderTitle, c.ReminderBody, user.UserId, now);
        if (reminders.IsFailure)
        {
            return reminders.Error;
        }

        var certificate = type.SetCertificateTemplate(c.CertificateTemplateCode, user.UserId, now);
        if (certificate.IsFailure)
        {
            return certificate.Error;
        }

        type.SetHolderEntityTypes(c.HolderEntityTypes, user.UserId, now);
        type.SetActive(c.IsActive, user.UserId, now);
        await uow.SaveChangesAsync(cancellationToken);
        return type.ToDto();
    }
}

// ---------- Workflow commands (from service processes) ----------

/// <summary>Issues an item for an application (the holder is a person or an organisation version).</summary>
public sealed record IssueItemCommand(IssueRegistryItem Request) : ICommand<Guid>;

internal sealed class IssueItemHandler(IRegistryItemRepository items, IRegistryItemTypeRepository types, IEntityRepository entities, IUnitOfWork uow, TimeProvider clock)
    : ICommandHandler<IssueItemCommand, Guid>
{
    public async Task<Result<Guid>> Handle(IssueItemCommand command, CancellationToken cancellationToken)
    {
        var r = command.Request;
        if (await types.GetAsync(r.TypeCode, cancellationToken) is not { } type)
        {
            return RegistryItemErrors.TypeNotFound(r.TypeCode);
        }

        // A workflow step may run again (retry, replay): one application issues at most one item of a type.
        if (r.ApplicationId is { } applicationId && await items.FindIssuedForApplicationAsync(applicationId, type.Id, cancellationToken) is { } existing)
        {
            return existing.Id;
        }

        RegistryItem? parent = null;
        if (r.ParentItemId is { } parentId && (parent = await items.GetAsync(parentId, cancellationToken)) is null)
        {
            return RegistryItemErrors.NotFound(parentId);
        }

        ItemHolder holder;
        // "Organization" is the contract's original name for an entity holder; both are accepted.
        if (string.Equals(r.HolderKind, nameof(HolderKind.Entity), StringComparison.OrdinalIgnoreCase)
            || string.Equals(r.HolderKind, "Organization", StringComparison.OrdinalIgnoreCase))
        {
            if (!Guid.TryParse(r.HolderId, out var entityId) || await entities.GetAsync(entityId, cancellationToken) is not { } entity)
            {
                return EntityErrors.NotFound(Guid.TryParse(r.HolderId, out var g) ? g : Guid.Empty);
            }

            holder = new ItemHolder(HolderKind.Entity, entity.Id.ToString(), entity.Name, entity.Version, entity.TypeCode);
        }
        else
        {
            holder = new ItemHolder(HolderKind.Person, r.HolderId, LocalizedText.From(r.HolderName));
        }

        var issued = RegistryItem.Issue(type, holder, r.Data, r.ApplicationId, $"workflow:{r.ApplicationId}", clock.GetUtcNow(), parent, r.Months);
        if (issued.IsFailure)
        {
            return issued.Error;
        }

        items.Add(issued.Value);
        await uow.SaveChangesAsync(cancellationToken);
        return issued.Value.Id;
    }
}

public sealed record RenewItemCommand(RenewRegistryItem Request) : ICommand<Unit>;

internal sealed class RenewItemHandler(IRegistryItemRepository items, IRegistryItemTypeRepository types, IUnitOfWork uow, TimeProvider clock) : ICommandHandler<RenewItemCommand, Unit>
{
    public async Task<Result<Unit>> Handle(RenewItemCommand command, CancellationToken cancellationToken)
    {
        var r = command.Request;
        if (await items.GetAsync(r.ItemId, cancellationToken) is not { } item)
        {
            return RegistryItemErrors.NotFound(r.ItemId);
        }

        var type = await types.GetAsync(item.TypeCode, cancellationToken);
        var months = r.Months ?? type?.ValidityMonths ?? 12;
        if (type?.CheckTerm(months) is { IsFailure: true } badTerm)
        {
            return badTerm.Error;
        }

        var renewed = item.Renew(months, r.ApplicationId, $"workflow:{r.ApplicationId}", clock.GetUtcNow());
        if (renewed.IsFailure)
        {
            return renewed.Error;
        }

        await uow.SaveChangesAsync(cancellationToken);
        return Unit.Value;
    }
}

public sealed record AmendItemCommand(AmendRegistryItem Request) : ICommand<Unit>;

internal sealed class AmendItemHandler(IRegistryItemRepository items, IUnitOfWork uow, TimeProvider clock) : ICommandHandler<AmendItemCommand, Unit>
{
    public async Task<Result<Unit>> Handle(AmendItemCommand command, CancellationToken cancellationToken)
    {
        var r = command.Request;
        if (await items.GetAsync(r.ItemId, cancellationToken) is not { } item)
        {
            return RegistryItemErrors.NotFound(r.ItemId);
        }

        var amended = item.Amend(r.Data, null, r.ApplicationId, $"workflow:{r.ApplicationId}", clock.GetUtcNow());
        if (amended.IsFailure)
        {
            return amended.Error;
        }

        await uow.SaveChangesAsync(cancellationToken);
        return Unit.Value;
    }
}

public sealed record ChangeItemStatusFromWorkflowCommand(ChangeRegistryItemStatus Request) : ICommand<Unit>;

internal sealed class ChangeItemStatusFromWorkflowHandler(IRegistryItemRepository items, IUnitOfWork uow, TimeProvider clock) : ICommandHandler<ChangeItemStatusFromWorkflowCommand, Unit>
{
    public async Task<Result<Unit>> Handle(ChangeItemStatusFromWorkflowCommand command, CancellationToken cancellationToken)
    {
        var r = command.Request;
        if (await items.GetAsync(r.ItemId, cancellationToken) is not { } item)
        {
            return RegistryItemErrors.NotFound(r.ItemId);
        }

        if (!Enum.TryParse<RegistryItemStatus>(r.Status, ignoreCase: true, out var status))
        {
            return Error.Invalid("Registry.InvalidStatus", "status", Message.Of("item.status", "Choose one of the listed statuses."));
        }

        var changed = item.ChangeStatus(status, r.Note, r.ApplicationId, $"workflow:{r.ApplicationId}", clock.GetUtcNow());
        if (changed.IsFailure)
        {
            return changed.Error;
        }

        await uow.SaveChangesAsync(cancellationToken);
        return Unit.Value;
    }
}

/// <summary>Expires items whose validity has passed (run on a schedule).</summary>
public sealed record ExpireDueItemsCommand : ICommand<int>;

internal sealed class ExpireDueItemsHandler(IRegistryItemRepository items, IUnitOfWork uow, TimeProvider clock) : ICommandHandler<ExpireDueItemsCommand, int>
{
    public async Task<Result<int>> Handle(ExpireDueItemsCommand command, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var due = await items.ListDueForExpiryAsync(now, 200, cancellationToken);
        var expired = due.Count(i => i.ExpireIfDue(now));
        if (expired > 0)
        {
            await uow.SaveChangesAsync(cancellationToken);
        }

        return expired;
    }
}

/// <summary>
/// Sends due expiry reminders (run on a schedule): to the holder, or to every active representative of the holding
/// organisation. Texts come from the item type (per language, placeholders filled).
/// </summary>
public sealed record SendExpiryRemindersCommand : ICommand<int>;

internal sealed class SendExpiryRemindersHandler(
    IRegistryItemRepository items, IRegistryItemTypeRepository types, IEntityRepository entities, IEventBus bus, IUnitOfWork uow, TimeProvider clock)
    : ICommandHandler<SendExpiryRemindersCommand, int>
{
    public async Task<Result<int>> Handle(SendExpiryRemindersCommand command, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var typeMap = (await types.ListAsync(cancellationToken)).Where(t => t.ReminderDays.Count > 0).ToDictionary(t => t.Id);
        if (typeMap.Count == 0)
        {
            return 0;
        }

        var sent = 0;
        var horizon = typeMap.Values.Max(t => t.ReminderDays.Max());
        foreach (var item in await items.ListExpiringAsync(now, horizon, 500, cancellationToken))
        {
            if (!typeMap.TryGetValue(item.TypeCode, out var type) || item.TakeDueReminder(type.ReminderDays, now) is null)
            {
                continue;
            }

            var title = Fill(type.ReminderTitle ?? RegistryItemType.DefaultReminderTitle, type, item);
            var body = Fill(type.ReminderBody ?? RegistryItemType.DefaultReminderBody, type, item);
            IEnumerable<string> recipients = item.Holder.Kind == HolderKind.Person
                ? [item.Holder.Id]
                : Guid.TryParse(item.Holder.Id, out var entityId) && await entities.GetAsync(entityId, cancellationToken) is { } org
                    ? org.ActiveRepresentatives(now).Select(r => r.UserId).OfType<string>().Distinct()
                    : [];
            foreach (var userId in recipients)
            {
                await bus.PublishAsync(new Dsp.Contracts.Notifications.SendNotification(
                    Guid.NewGuid(), userId, null, null, title.Values, body.Values, null, item.Number, "registry-expiry"), cancellationToken);
                sent++;
            }
        }

        await uow.SaveChangesAsync(cancellationToken);
        return sent;
    }

    private static LocalizedText Fill(LocalizedText template, RegistryItemType type, RegistryItem item) =>
        LocalizedText.From(template.Values.ToDictionary(
            kv => kv.Key,
            kv => kv.Value
                .Replace("{type}", type.Name.Get(kv.Key), StringComparison.Ordinal)
                .Replace("{number}", item.Number, StringComparison.Ordinal)
                .Replace("{expiresOn}", item.ExpiresAt?.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty, StringComparison.Ordinal)));
}

// ---------- Integration events ----------

internal sealed class PublishRegistryItemChanged(IRegistryItemRepository items, IRegistryItemTypeRepository types, IEventBus bus) : IDomainEventHandler<RegistryItemChangedDomainEvent>
{
    public async Task Handle(RegistryItemChangedDomainEvent e, CancellationToken cancellationToken)
    {
        if (await items.GetAsync(e.ItemId, cancellationToken) is not { } item)
        {
            return;
        }

        if (e.Action == RegistryItemAction.Issued)
        {
            await bus.PublishAsync(new RegistryItemIssued(item.Id, item.TypeCode, item.Number, item.Holder.Kind.ToString(), item.Holder.Id,
                item.SourceApplicationId, item.IssuedAt, item.ExpiresAt), cancellationToken);
        }
        else
        {
            await bus.PublishAsync(new RegistryItemChanged(item.Id, item.Number, e.Action.ToString(), item.Status.ToString(), item.ExpiresAt, e.OccurredAt), cancellationToken);
        }

        // Records whose type has a certificate layout get a fresh certificate with each issue, renewal and amendment
        // (Documents supersedes the earlier ones). Sent in the same transaction as the change (outbox).
        if (e.Action is RegistryItemAction.Issued or RegistryItemAction.Renewed or RegistryItemAction.Amended
            && await types.GetAsync(item.TypeCode, cancellationToken) is { CertificateTemplateCode: { } template } type)
        {
            var applicationId = item.History.LastOrDefault(h => h.Action == e.Action)?.ApplicationId ?? item.SourceApplicationId;
            var snapshot = new System.Text.Json.Nodes.JsonObject
            {
                ["item"] = new System.Text.Json.Nodes.JsonObject
                {
                    ["id"] = item.Id.ToString(),
                    ["number"] = item.Number,
                    ["typeCode"] = item.TypeCode,
                    ["typeName"] = System.Text.Json.Nodes.JsonNode.Parse(type.Name.ToJson()),
                    ["status"] = item.Status.ToString(),
                    ["issuedAt"] = item.IssuedAt.ToString("O"),
                    ["expiresAt"] = item.ExpiresAt?.ToString("O"),
                    ["holderName"] = System.Text.Json.Nodes.JsonNode.Parse(item.Holder.Name.ToJson()),
                    ["holderKind"] = item.Holder.Kind.ToString(),
                },
                ["data"] = System.Text.Json.Nodes.JsonNode.Parse(string.IsNullOrWhiteSpace(item.Data) ? "{}" : item.Data),
                ["application"] = new System.Text.Json.Nodes.JsonObject(),
            };
            var commandId = new Guid(System.Security.Cryptography.MD5.HashData(System.Text.Encoding.UTF8.GetBytes($"{item.Id}:{e.Action}:{e.OccurredAt:O}")));
            await bus.PublishAsync(new Dsp.Contracts.Documents.IssueCertificate(commandId, template, applicationId, item.Id,
                item.Holder.Kind == HolderKind.Person ? item.Holder.Id : null,
                item.Holder.Kind == HolderKind.Entity && Guid.TryParse(item.Holder.Id, out var org) ? org : null,
                item.Holder.Name.Values.ToDictionary(kv => kv.Key, kv => kv.Value), snapshot.ToJsonString(), item.ExpiresAt, e.OccurredAt), cancellationToken);
        }
    }
}
