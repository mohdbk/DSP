using Dsp.Contracts.Reference;
using Dsp.Platform.Application.Abstractions;
using Dsp.Platform.Application.Messaging;
using Dsp.Platform.Domain;
using Dsp.Platform.Domain.Localization;
using Dsp.Reference.Domain.Lists;

namespace Dsp.Reference.Application.Lists;

public interface IReferenceListRepository
{
    Task<ReferenceList?> GetAsync(string code, CancellationToken cancellationToken);
    Task<IReadOnlyList<ReferenceList>> ListAsync(CancellationToken cancellationToken);
    void Add(ReferenceList list);
}

public sealed record ListSummaryDto(string Code, LocalizedText Name, LocalizedText? Description, string? ParentListCode, int ItemCount, int Version);

public sealed record PublicItemDto(string Code, LocalizedText Labels, string? ParentCode);

/// <summary>A list as forms use it: active items only, in order.</summary>
public sealed record PublicListDto(string Code, LocalizedText Name, string? ParentListCode, int Version, IReadOnlyList<PublicItemDto> Items);

public sealed record ItemDto(string Code, LocalizedText Labels, int Order, string? ParentCode, bool IsActive, IReadOnlyDictionary<string, string> ExternalCodes);

public sealed record ListDto(string Code, LocalizedText Name, LocalizedText? Description, string? ParentListCode, int Version,
    IReadOnlyList<ItemDto> Items, DateTimeOffset UpdatedAt, string UpdatedBy);

internal static class Mapping
{
    public static ListSummaryDto ToSummary(this ReferenceList l) => new(l.Id, l.Name, l.Description, l.ParentListCode, l.Items.Count, l.Version);

    public static PublicListDto ToPublic(this ReferenceList l, string? parent) => new(l.Id, l.Name, l.ParentListCode, l.Version,
        [.. l.Items.Where(i => i.IsActive && (parent is null || i.ParentCode == parent)).OrderBy(i => i.Order).ThenBy(i => i.Code)
            .Select(i => new PublicItemDto(i.Code, i.Labels, i.ParentCode))]);

    public static ListDto ToDto(this ReferenceList l) => new(l.Id, l.Name, l.Description, l.ParentListCode, l.Version,
        [.. l.Items.OrderBy(i => i.Order).ThenBy(i => i.Code).Select(i => new ItemDto(i.Code, i.Labels, i.Order, i.ParentCode, i.IsActive, i.ExternalCodes))],
        l.UpdatedAt, l.UpdatedBy);

    public static Error NotFound(string code) => Error.NotFound("Reference.ListNotFound", $"Reference list '{code}' was not found.");
}

// ---------- Public (forms) ----------

public sealed record ListPublicListsQuery : IQuery<IReadOnlyList<ListSummaryDto>>;

internal sealed class ListPublicListsHandler(IReferenceListRepository lists) : IQueryHandler<ListPublicListsQuery, IReadOnlyList<ListSummaryDto>>
{
    public async Task<Result<IReadOnlyList<ListSummaryDto>>> Handle(ListPublicListsQuery query, CancellationToken cancellationToken) =>
        (await lists.ListAsync(cancellationToken)).OrderBy(l => l.Id).Select(l => l.ToSummary()).ToList();
}

/// <summary>Active items of a list (optionally those under one parent item), for rendering and validating forms.</summary>
public sealed record GetPublicListQuery(string Code, string? Parent) : IQuery<PublicListDto>;

internal sealed class GetPublicListHandler(IReferenceListRepository lists) : IQueryHandler<GetPublicListQuery, PublicListDto>
{
    public async Task<Result<PublicListDto>> Handle(GetPublicListQuery q, CancellationToken cancellationToken) =>
        await lists.GetAsync(q.Code, cancellationToken) is { } list ? list.ToPublic(q.Parent) : Mapping.NotFound(q.Code);
}

/// <summary>The item an external system's code maps to (for data migrations).</summary>
public sealed record MapExternalCodeQuery(string Code, string System, string Value) : IQuery<ItemDto>;

internal sealed class MapExternalCodeHandler(IReferenceListRepository lists) : IQueryHandler<MapExternalCodeQuery, ItemDto>
{
    public async Task<Result<ItemDto>> Handle(MapExternalCodeQuery q, CancellationToken cancellationToken)
    {
        if (await lists.GetAsync(q.Code, cancellationToken) is not { } list)
        {
            return Mapping.NotFound(q.Code);
        }

        return list.FindByExternalCode(q.System, q.Value) is { } i
            ? new ItemDto(i.Code, i.Labels, i.Order, i.ParentCode, i.IsActive, i.ExternalCodes)
            : Error.NotFound("Reference.NoMapping", $"No item of '{q.Code}' has {q.System} code '{q.Value}'.");
    }
}

// ---------- Back office ----------

public sealed record ListAllListsQuery : IQuery<IReadOnlyList<ListSummaryDto>>;

internal sealed class ListAllListsHandler(IReferenceListRepository lists) : IQueryHandler<ListAllListsQuery, IReadOnlyList<ListSummaryDto>>
{
    public async Task<Result<IReadOnlyList<ListSummaryDto>>> Handle(ListAllListsQuery query, CancellationToken cancellationToken) =>
        (await lists.ListAsync(cancellationToken)).OrderBy(l => l.Id).Select(l => l.ToSummary()).ToList();
}

public sealed record GetListQuery(string Code) : IQuery<ListDto>;

internal sealed class GetListHandler(IReferenceListRepository lists) : IQueryHandler<GetListQuery, ListDto>
{
    public async Task<Result<ListDto>> Handle(GetListQuery q, CancellationToken cancellationToken) =>
        await lists.GetAsync(q.Code, cancellationToken) is { } list ? list.ToDto() : Mapping.NotFound(q.Code);
}

public sealed record UpsertListCommand(string Code, LocalizedText Name, LocalizedText? Description, string? ParentListCode) : ICommand<ListDto>;

internal sealed class UpsertListHandler(IReferenceListRepository lists, IEventBus bus, ICurrentUser user, IUnitOfWork uow, TimeProvider clock, LanguageSettings languages)
    : ICommandHandler<UpsertListCommand, ListDto>
{
    public async Task<Result<ListDto>> Handle(UpsertListCommand c, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        if (!string.IsNullOrWhiteSpace(c.ParentListCode) && await lists.GetAsync(c.ParentListCode.Trim(), cancellationToken) is null)
        {
            return Mapping.NotFound(c.ParentListCode);
        }

        ReferenceList list;
        if (await lists.GetAsync(c.Code, cancellationToken) is { } existing)
        {
            var updated = existing.Update(c.Name, c.Description, c.ParentListCode, user.UserId, now, languages.RequiredCodes);
            if (updated.IsFailure)
            {
                return updated.Error;
            }

            list = existing;
        }
        else
        {
            var created = ReferenceList.Create((c.Code ?? string.Empty).Trim(), c.Name, c.Description, c.ParentListCode, user.UserId, now, languages.RequiredCodes);
            if (created.IsFailure)
            {
                return created.Error;
            }

            list = created.Value;
            lists.Add(list);
        }

        await bus.PublishAsync(new ReferenceListChanged(list.Id, list.Version, now), cancellationToken);
        await uow.SaveChangesAsync(cancellationToken);
        return list.ToDto();
    }
}

public sealed record UpsertItemCommand(string ListCode, string Code, LocalizedText Labels, int Order, string? ParentCode, IReadOnlyDictionary<string, string>? ExternalCodes)
    : ICommand<ListDto>;

internal sealed class UpsertItemHandler(IReferenceListRepository lists, IEventBus bus, ICurrentUser user, IUnitOfWork uow, TimeProvider clock, LanguageSettings languages)
    : ICommandHandler<UpsertItemCommand, ListDto>
{
    public async Task<Result<ListDto>> Handle(UpsertItemCommand c, CancellationToken cancellationToken)
    {
        if (await lists.GetAsync(c.ListCode, cancellationToken) is not { } list)
        {
            return Mapping.NotFound(c.ListCode);
        }

        if (list.ParentListCode is { } parentList && !string.IsNullOrWhiteSpace(c.ParentCode)
            && (await lists.GetAsync(parentList, cancellationToken))?.Items.Any(i => i.Code == c.ParentCode.Trim()) != true)
        {
            return Error.Invalid("Reference.Invalid", "parentCode", Message.Of("referenceList.chooseParent", "Choose the parent item from \"{{list}}\".", ("list", parentList)));
        }

        var now = clock.GetUtcNow();
        var item = list.UpsertItem(c.Code, c.Labels, c.Order, c.ParentCode, c.ExternalCodes, user.UserId, now, languages.RequiredCodes);
        if (item.IsFailure)
        {
            return item.Error;
        }

        await bus.PublishAsync(new ReferenceListChanged(list.Id, list.Version, now), cancellationToken);
        await uow.SaveChangesAsync(cancellationToken);
        return list.ToDto();
    }
}

public sealed record SetItemActiveCommand(string ListCode, string Code, bool Active) : ICommand<ListDto>;

internal sealed class SetItemActiveHandler(IReferenceListRepository lists, IEventBus bus, ICurrentUser user, IUnitOfWork uow, TimeProvider clock)
    : ICommandHandler<SetItemActiveCommand, ListDto>
{
    public async Task<Result<ListDto>> Handle(SetItemActiveCommand c, CancellationToken cancellationToken)
    {
        if (await lists.GetAsync(c.ListCode, cancellationToken) is not { } list)
        {
            return Mapping.NotFound(c.ListCode);
        }

        var now = clock.GetUtcNow();
        var result = list.SetItemActive(c.Code, c.Active, user.UserId, now);
        if (result.IsFailure)
        {
            return result.Error;
        }

        await bus.PublishAsync(new ReferenceListChanged(list.Id, list.Version, now), cancellationToken);
        await uow.SaveChangesAsync(cancellationToken);
        return list.ToDto();
    }
}
