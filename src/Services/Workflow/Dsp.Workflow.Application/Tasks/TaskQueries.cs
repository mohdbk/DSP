using Dsp.Contracts.Access;
using Dsp.Platform.Application.Abstractions;
using Dsp.Platform.Application.Lists;
using Dsp.Platform.Application.Messaging;
using Dsp.Platform.Domain;
using Dsp.Workflow.Application.Abstractions;
using Dsp.Workflow.Domain.Tasks;

namespace Dsp.Workflow.Application.Tasks;

public enum TaskScope
{
    /// <summary>Tasks assigned to me (default status: Claimed).</summary>
    Mine,

    /// <summary>Unclaimed tasks in my queues (default status: Open).</summary>
    Available,

    /// <summary>Every task (supervisors).</summary>
    All,
}

/// <summary>The inbox list: a scope (mine / available / all) plus the platform list query.</summary>
public sealed record ListTasksQuery(TaskScope Scope, ListRequest List) : IQuery<ListPage<HumanTaskDto>>;

/// <summary>Sortable / filterable fields of the task list.</summary>
public static class TaskLists
{
    private static readonly HumanTaskStatus[] Active = [HumanTaskStatus.Open, HumanTaskStatus.Claimed];

    public static ListSpec<HumanTask> Spec(string userId, DateTimeOffset now) => new ListSpec<HumanTask>()
        .Search((q, text) =>
        {
            var term = text.ToLowerInvariant();
            return q.Where(t => t.SearchText.Contains(term));
        })
        .Sort("dueAt", t => t.DueAt ?? DateTimeOffset.MaxValue)
        .Sort("createdAt", t => t.CreatedAt)
        .Sort("referenceNumber", t => t.ReferenceNumber)
        .Sort("status", t => t.Status)
        .Sort("queue", t => t.Queue)
        // Names are stored per language (JSON) and cannot be ordered in SQL: the id keeps each person's tasks together.
        .Sort("assignee", t => t.AssigneeId)
        .DefaultSort("dueAt", "createdAt")
        .FilterEnum("status", (HumanTask t) => t.Status)
        .FilterIn("serviceCode", t => t.ServiceCode)
        .FilterIn("queue", t => t.Queue)
        .Filter("applicationId", (q, values) =>
        {
            var ids = values.Select(v => Guid.TryParse(v, out var id) ? id : Guid.Empty).ToList();
            return q.Where(t => ids.Contains(t.ApplicationId));
        })
        .Filter("assignee", (q, values) => values[0] switch
        {
            "none" => q.Where(t => t.AssigneeId == null),
            "me" => q.Where(t => t.AssigneeId == userId),
            var other => q.Where(t => t.AssigneeId == other),
        })
        .Filter("sla", (q, values) => values[0].ToLowerInvariant() switch
        {
            "overdue" => q.Where(t => Active.Contains(t.Status) && t.DueAt != null && t.DueAt <= now),
            "duesoon" => q.Where(t => Active.Contains(t.Status) && t.DueAt != null && t.DueAt > now && t.WarnAt != null && t.WarnAt <= now),
            "ontrack" => q.Where(t => Active.Contains(t.Status) && t.DueAt != null && t.DueAt > now && (t.WarnAt == null || t.WarnAt > now)),
            "none" => q.Where(t => t.DueAt == null),
            _ => q,
        })
        .RangeDate("dueAt", t => t.DueAt)
        .RangeDate("createdAt", t => t.CreatedAt)
        .Facet("queue", t => t.Queue)
        .Facet("serviceCode", t => t.ServiceCode)
        .Facet("status", t => t.Status);

    /// <summary>The tasks a scope may see, before the list query (null = forbidden).</summary>
    public static async Task<IQueryable<HumanTask>?> ScopeAsync(TaskScope scope, IHumanTaskRepository tasks, ICurrentUser user, IAccessResolver access, CancellationToken ct)
    {
        var query = tasks.Query();
        switch (scope)
        {
            case TaskScope.Mine:
                return query.Where(t => t.AssigneeId == user.UserId);
            case TaskScope.Available:
                var roles = (await access.GetCurrentAsync(ct)).Roles.ToList();
                return query.Where(t => t.AssigneeId == null && roles.Contains(t.Queue));
            default:
                // Seeing other officers' work is a supervisor capability.
                return (await access.GetCurrentAsync(ct)).Has(Permissions.Tasks.Reassign) ? query : null;
        }
    }
}

internal sealed class ListTasksHandler(IHumanTaskRepository repository, ICurrentUser user, IAccessResolver access, IListExecutor lists, TimeProvider clock)
    : IQueryHandler<ListTasksQuery, ListPage<HumanTaskDto>>
{
    public async Task<Result<ListPage<HumanTaskDto>>> Handle(ListTasksQuery query, CancellationToken cancellationToken)
    {
        if (await TaskLists.ScopeAsync(query.Scope, repository, user, access, cancellationToken) is not { } scoped)
        {
            return Error.Forbidden("Tasks.ScopeForbidden", "Viewing all tasks requires the tasks.reassign permission.");
        }

        // Without a status filter, "mine" shows claimed work and "available" open work (as before).
        var list = query.List;
        if (list.Values("status").Count == 0 && query.Scope != TaskScope.All)
        {
            list = list.WithFilter("status", query.Scope == TaskScope.Mine ? nameof(HumanTaskStatus.Claimed) : nameof(HumanTaskStatus.Open));
        }

        var now = clock.GetUtcNow();
        var page = await lists.ExecuteAsync(scoped, TaskLists.Spec(user.UserId, now), list, cancellationToken);
        return page.IsFailure ? page.Error : page.Value.Map(t => t.ToDto(now));
    }
}

public sealed record TaskCountsDto(int Mine, int Available, int? All, int Overdue, int DueToday);

/// <summary>Counts for the inbox tabs and the dashboard tiles. Overdue / due today cover my work and my queues' open tasks.</summary>
public sealed record GetTaskCountsQuery : IQuery<TaskCountsDto>;

internal sealed class GetTaskCountsHandler(IHumanTaskRepository repository, IWorkingCalendarRepository calendars, ICurrentUser user, IAccessResolver access, IListExecutor lists, TimeProvider clock)
    : IQueryHandler<GetTaskCountsQuery, TaskCountsDto>
{
    public async Task<Result<TaskCountsDto>> Handle(GetTaskCountsQuery query, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var spec = TaskLists.Spec(user.UserId, now);
        var current = await access.GetCurrentAsync(cancellationToken);
        var roles = current.Roles.ToList();
        var active = new[] { HumanTaskStatus.Open, HumanTaskStatus.Claimed };

        async Task<int> Count(IQueryable<HumanTask> source) =>
            (await lists.ExecuteAsync(source, spec, ListRequest.Default with { PageSize = 1 }, cancellationToken)).Value.TotalCount;

        var all = repository.Query();
        var myWork = all.Where(t => active.Contains(t.Status) && (t.AssigneeId == user.UserId || (t.AssigneeId == null && roles.Contains(t.Queue))));
        var calendar = await calendars.GetOrCreateAsync(cancellationToken);
        var zone = TimeZoneInfo.FindSystemTimeZoneById(calendar.TimeZoneId);
        var local = TimeZoneInfo.ConvertTime(now, zone);
        var endOfDay = new DateTimeOffset(local.Date.AddDays(1), local.Offset);

        return new TaskCountsDto(
            await Count(all.Where(t => t.AssigneeId == user.UserId && t.Status == HumanTaskStatus.Claimed)),
            await Count(all.Where(t => t.AssigneeId == null && t.Status == HumanTaskStatus.Open && roles.Contains(t.Queue))),
            current.Has(Permissions.Tasks.Reassign) ? await Count(all.Where(t => active.Contains(t.Status))) : null,
            await Count(myWork.Where(t => t.DueAt != null && t.DueAt <= now)),
            await Count(myWork.Where(t => t.DueAt != null && t.DueAt > now && t.DueAt < endOfDay)));
    }
}

public sealed record GetTaskQuery(Guid Id) : IQuery<HumanTaskDto>;

internal sealed class GetTaskHandler(IHumanTaskRepository repository) : IQueryHandler<GetTaskQuery, HumanTaskDto>
{
    public async Task<Result<HumanTaskDto>> Handle(GetTaskQuery query, CancellationToken cancellationToken)
    {
        var task = await repository.GetAsync(query.Id, cancellationToken);
        return task is null ? HumanTaskErrors.NotFound(query.Id) : task.ToDto();
    }
}
