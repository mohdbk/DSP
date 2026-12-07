using System.Text.RegularExpressions;
using Dsp.Platform.Domain;
using Dsp.Platform.Domain.Localization;

namespace Dsp.Workflow.Domain.Tasks;

/// <summary>
/// Settings of a task queue (a role code), managed in the back office: its team leaders, used by the assignment rule
/// "the team leader of the queue that handled step X" (the least busy leader gets the task).
/// </summary>
public sealed partial class QueueSettings : AggregateRoot<string>
{
    private QueueSettings() { } // EF Core

    public List<QueueLeader> Leaders { get; private set; } = [];

    /// <summary>Display name (both languages) shown instead of the role code; null = show the code.</summary>
    public LocalizedText? Name { get; private set; }

    public void SetName(LocalizedText? name, string actor, DateTimeOffset now) =>
        (Name, UpdatedAt, UpdatedBy) = (name is { IsEmpty: false } ? name : null, now, actor);
    public DateTimeOffset UpdatedAt { get; private set; }
    public string UpdatedBy { get; private set; } = null!;

    [GeneratedRegex("^[a-z0-9][a-z0-9._-]{0,99}$")]
    private static partial Regex RoleCode();

    public static Result<QueueSettings> Create(string queue, IReadOnlyList<QueueLeader> leaders, string actor, DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(queue) || !RoleCode().IsMatch(queue))
        {
            return Error.Invalid("Queues.Invalid", "queue", Message.Of("queue.code", "The queue must be a role code."));
        }

        var settings = new QueueSettings { Id = queue };
        var updated = settings.SetLeaders(leaders, actor, now);
        return updated.IsFailure ? updated.Error : settings;
    }

    public Result SetLeaders(IReadOnlyList<QueueLeader> leaders, string actor, DateTimeOffset now)
    {
        var list = (leaders ?? []).Where(l => !string.IsNullOrWhiteSpace(l.UserId)).Select(l => l with { UserId = l.UserId.Trim() }).ToList();
        if (list.Count > 20 || list.GroupBy(l => l.UserId, StringComparer.OrdinalIgnoreCase).Any(g => g.Count() > 1))
        {
            return Error.Invalid("Queues.Invalid", "leaders", Message.Of("queue.leaders", "Choose at most 20 team leaders, each once."));
        }

        (Leaders, UpdatedAt, UpdatedBy) = (list, now, actor);
        return Result.Success();
    }
}

public sealed record QueueLeader(string UserId, LocalizedText Name);
