using Dsp.Workflow.Application.Abstractions;
using Dsp.Workflow.Domain.Tasks;
using Microsoft.EntityFrameworkCore;

namespace Dsp.Workflow.Infrastructure.Persistence;

internal sealed class HumanTaskRepository(WorkflowDbContext db) : IHumanTaskRepository
{
    public async Task<HumanTask?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        db.HumanTasks.Local.FirstOrDefault(t => t.Id == id)
        ?? await db.HumanTasks.FirstOrDefaultAsync(t => t.Id == id, cancellationToken);

    public IQueryable<HumanTask> Query() => db.HumanTasks.AsNoTracking();

    public async Task<IReadOnlyDictionary<string, QueueWorkload>> WorkloadByQueueAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        var rows = await db.HumanTasks.AsNoTracking()
            .Where(t => t.Status == HumanTaskStatus.Open || t.Status == HumanTaskStatus.Claimed)
            .GroupBy(t => t.Queue)
            .Select(g => new
            {
                Queue = g.Key,
                Open = g.Count(),
                Unassigned = g.Count(t => t.AssigneeId == null),
                Overdue = g.Count(t => t.DueAt != null && t.DueAt <= now),
            })
            .ToListAsync(cancellationToken);
        return rows.ToDictionary(r => r.Queue, r => new QueueWorkload(r.Open, r.Unassigned, r.Overdue));
    }

    public async Task<(IReadOnlyList<HumanTask> Items, int TotalCount)> SearchAsync(HumanTaskSearchCriteria c, CancellationToken cancellationToken)
    {
        var query = db.HumanTasks.AsNoTracking().AsQueryable();

        if (c.AssigneeId is not null)
        {
            query = query.Where(t => t.AssigneeId == c.AssigneeId);
        }

        if (c.Queues is { Count: > 0 } queues)
        {
            query = query.Where(t => queues.Contains(t.Queue));
        }

        if (c.Status is { } status)
        {
            query = query.Where(t => t.Status == status);
        }

        if (c.ApplicationId is { } applicationId)
        {
            query = query.Where(t => t.ApplicationId == applicationId);
        }

        if (c.Sla is { } sla && c.Now is { } now)
        {
            var active = new[] { HumanTaskStatus.Open, HumanTaskStatus.Claimed };
            query = sla switch
            {
                SlaState.Overdue => query.Where(t => active.Contains(t.Status) && t.DueAt != null && t.DueAt <= now),
                SlaState.DueSoon => query.Where(t => active.Contains(t.Status) && t.DueAt != null && t.DueAt > now && t.WarnAt != null && t.WarnAt <= now),
                SlaState.OnTrack => query.Where(t => active.Contains(t.Status) && t.DueAt != null && t.DueAt > now && (t.WarnAt == null || t.WarnAt > now)),
                _ => query.Where(t => t.DueAt == null),
            };
        }

        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderBy(t => t.DueAt == null).ThenBy(t => t.DueAt).ThenBy(t => t.CreatedAt) // most urgent first
            .Skip((c.Page - 1) * c.PageSize)
            .Take(c.PageSize)
            .ToListAsync(cancellationToken);

        return (items, total);
    }

    public async Task<HumanTask?> FindLatestForStepAsync(Guid applicationId, string stepId, bool completedOnly, CancellationToken cancellationToken) =>
        await db.HumanTasks.AsNoTracking()
            .Where(t => t.ApplicationId == applicationId && t.StepId == stepId && (!completedOnly || t.Status == HumanTaskStatus.Completed))
            .OrderByDescending(t => t.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

    public Task<int> CountActiveAssignedAsync(string userId, CancellationToken cancellationToken) =>
        db.HumanTasks.CountAsync(t => t.AssigneeId == userId && t.Status == HumanTaskStatus.Claimed, cancellationToken);

    public async Task<IReadOnlyList<HumanTask>> GetManyAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken) =>
        await db.HumanTasks.Where(t => ids.Contains(t.Id)).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<string>> ListQueuesAsync(CancellationToken cancellationToken) =>
        await db.HumanTasks.Select(t => t.Queue).Distinct().ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<HumanTask>> ListSlaDueAsync(DateTimeOffset now, int take, CancellationToken cancellationToken) =>
        await db.HumanTasks
            .Where(t => (t.Status == HumanTaskStatus.Open || t.Status == HumanTaskStatus.Claimed) && t.DueAt != null
                && ((t.WarnAt != null && t.WarnAt <= now && t.WarnedAt == null) || (t.DueAt <= now && t.EscalatedAt == null)))
            .OrderBy(t => t.DueAt)
            .Take(take)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<HumanTask>> ListActiveByApplicationAsync(Guid applicationId, CancellationToken cancellationToken) =>
        await db.HumanTasks
            .Where(t => t.ApplicationId == applicationId && (t.Status == HumanTaskStatus.Open || t.Status == HumanTaskStatus.Claimed))
            .ToListAsync(cancellationToken);

    public void Add(HumanTask task) => db.HumanTasks.Add(task);
}
