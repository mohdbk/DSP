using Dsp.Platform.Domain;

namespace Dsp.Workflow.Domain.Timers;

/// <summary>
/// A point in time a waiting step should be resumed at: a wait step, or a step's time-out. Due timers are fired by the
/// workflow clock; a step that finished another way cancels its timer, so a late firing finds nothing to resume.
/// </summary>
public sealed class WorkflowTimer : AggregateRoot<Guid>
{
    private WorkflowTimer() { } // EF Core

    public Guid ApplicationId { get; private set; }
    public string WorkflowInstanceId { get; private set; } = null!;

    /// <summary>The process step that set the timer.</summary>
    public string StepId { get; private set; } = null!;

    public TimerKind Kind { get; private set; }
    public DateTimeOffset DueAt { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? FiredAt { get; private set; }
    public DateTimeOffset? CancelledAt { get; private set; }

    public bool IsPending => FiredAt is null && CancelledAt is null;

    public static WorkflowTimer Schedule(Guid id, Guid applicationId, string workflowInstanceId, string stepId, TimerKind kind, DateTimeOffset dueAt, DateTimeOffset now) => new()
    {
        Id = id,
        ApplicationId = applicationId,
        WorkflowInstanceId = workflowInstanceId,
        StepId = stepId,
        Kind = kind,
        DueAt = dueAt,
        CreatedAt = now,
    };

    /// <summary>Marks the timer fired (once). Returns false when it already fired or was cancelled.</summary>
    public bool Fire(DateTimeOffset now)
    {
        if (!IsPending)
        {
            return false;
        }

        FiredAt = now;
        return true;
    }

    public void Cancel(DateTimeOffset now)
    {
        if (IsPending)
        {
            CancelledAt = now;
        }
    }
}

public enum TimerKind
{
    /// <summary>A wait step: continue when due.</summary>
    Wait,

    /// <summary>A step's time-out: leave through its TimedOut exit when due.</summary>
    Timeout,
}
