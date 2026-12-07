using Dsp.Platform.Application.Lists;
using Dsp.Platform.Application.Abstractions;
using Dsp.Platform.Application.Messaging;
using Dsp.Platform.Domain;
using Dsp.Platform.Domain.Localization;
using Dsp.Workflow.Application.Abstractions;
using Dsp.Workflow.Domain.Tasks;

namespace Dsp.Workflow.Application.Tasks;

public sealed record QueueLeaderDto(string UserId, LocalizedText Name);

public sealed record QueueSettingsDto(string Queue, IReadOnlyList<QueueLeaderDto> Leaders, DateTimeOffset? UpdatedAt, string? UpdatedBy)
{
    public LocalizedText? Name { get; init; }

    /// <summary>Open or claimed tasks.</summary>
    public int Open { get; init; }

    public int Unassigned { get; init; }

    public int Overdue { get; init; }
}

/// <summary>Queues (configured ones and those that have tasks) with their names, team leaders and workload.</summary>
public sealed record ListQueuesQuery(ListRequest List) : IQuery<ListPage<QueueSettingsDto>>;

internal sealed class ListQueuesHandler(IQueueSettingsRepository settings, IHumanTaskRepository tasks, IListExecutor lists, TimeProvider clock)
    : IQueryHandler<ListQueuesQuery, ListPage<QueueSettingsDto>>
{
    private static readonly ListSpec<QueueSettingsDto> Spec = new ListSpec<QueueSettingsDto>()
        .Search((q, text) => q.Where(x => x.Queue.Contains(text, StringComparison.OrdinalIgnoreCase)
            || (x.Name != null && x.Name.Values.Values.Any(v => v.Contains(text, StringComparison.OrdinalIgnoreCase)))))
        .Sort("queue", x => x.Queue)
        .Sort("open", x => x.Open)
        .Sort("unassigned", x => x.Unassigned)
        .Sort("overdue", x => x.Overdue)
        .DefaultSort("queue")
        .FilterBool("hasLeaders", x => x.Leaders.Count > 0)
        .FilterBool("hasOverdue", x => x.Overdue > 0);

    public async Task<Result<ListPage<QueueSettingsDto>>> Handle(ListQueuesQuery query, CancellationToken cancellationToken)
    {
        var configured = (await settings.ListAsync(cancellationToken)).ToDictionary(s => s.Id);
        var workload = await tasks.WorkloadByQueueAsync(clock.GetUtcNow(), cancellationToken);
        var rows = configured.Keys.Union(await tasks.ListQueuesAsync(cancellationToken)).Distinct().Select(q =>
        {
            var w = workload.GetValueOrDefault(q) ?? new QueueWorkload(0, 0, 0);
            var dto = configured.TryGetValue(q, out var s)
                ? new QueueSettingsDto(q, [.. s.Leaders.Select(l => new QueueLeaderDto(l.UserId, l.Name))], s.UpdatedAt, s.UpdatedBy) { Name = s.Name }
                : new QueueSettingsDto(q, [], null, null);
            return dto with { Open = w.Open, Unassigned = w.Unassigned, Overdue = w.Overdue };
        }).ToList();
        return await lists.ExecuteAsync(rows.AsQueryable(), Spec, query.List, cancellationToken);
    }
}

public sealed record SetQueueLeadersCommand(string Queue, IReadOnlyList<QueueLeaderDto> Leaders, LocalizedText? Name = null) : ICommand<QueueSettingsDto>;

internal sealed class SetQueueLeadersHandler(IQueueSettingsRepository settings, ICurrentUser user, IUnitOfWork uow, TimeProvider clock)
    : ICommandHandler<SetQueueLeadersCommand, QueueSettingsDto>
{
    public async Task<Result<QueueSettingsDto>> Handle(SetQueueLeadersCommand c, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var leaders = (c.Leaders ?? []).Select(l => new QueueLeader(l.UserId, l.Name ?? LocalizedText.Empty)).ToList();
        QueueSettings queue;
        if (await settings.GetAsync(c.Queue, cancellationToken) is { } existing)
        {
            var updated = existing.SetLeaders(leaders, user.UserId, now);
            if (updated.IsFailure)
            {
                return updated.Error;
            }

            queue = existing;
        }
        else
        {
            var created = QueueSettings.Create((c.Queue ?? string.Empty).Trim(), leaders, user.UserId, now);
            if (created.IsFailure)
            {
                return created.Error;
            }

            queue = created.Value;
            settings.Add(queue);
        }

        queue.SetName(c.Name, user.UserId, now);
        await uow.SaveChangesAsync(cancellationToken);
        return new QueueSettingsDto(queue.Id, [.. queue.Leaders.Select(l => new QueueLeaderDto(l.UserId, l.Name))], queue.UpdatedAt, queue.UpdatedBy) { Name = queue.Name };
    }
}
