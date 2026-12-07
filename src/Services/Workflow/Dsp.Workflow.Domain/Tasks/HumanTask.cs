using Dsp.Platform.Domain;
using Dsp.Platform.Domain.Localization;

namespace Dsp.Workflow.Domain.Tasks;

/// <summary>
/// A unit of work for back-office staff created by a workflow's "Human task" activity.
/// The workflow instance waits (Elsa bookmark) until the task is completed with one of its allowed outcomes.
/// <code>
/// Open ──claim──▶ Claimed ──complete──▶ Completed
///  ▲                 │
///  └────release──────┘        (any non-final state) ──cancel──▶ Cancelled
/// </code>
/// </summary>
public sealed class HumanTask : AggregateRoot<Guid>
{
    private readonly List<TaskOutcome> _outcomes = [];

    private HumanTask() { } // EF Core

    public Guid ApplicationId { get; private set; }
    public string ReferenceNumber { get; private set; } = null!;
    public LocalizedText ServiceName { get; private set; } = null!;
    public LocalizedText Title { get; private set; } = null!;
    public LocalizedText? Instructions { get; private set; }

    /// <summary>Role code whose members may work the task.</summary>
    public string Queue { get; private set; } = null!;

    public string WorkflowInstanceId { get; private set; } = null!;
    public HumanTaskStatus Status { get; private set; }
    public string? AssigneeId { get; private set; }
    /// <summary>Assignee display name per language (from the identity provider), so every UI language shows it correctly.</summary>
    public LocalizedText? AssigneeName { get; private set; }
    public string? Outcome { get; private set; }
    public string? Note { get; private set; }

    /// <summary>Reasons picked from the outcome's reference list, with their labels as they read at the decision.</summary>
    public IReadOnlyList<TaskReason> Reasons => _reasons;

    private readonly List<TaskReason> _reasons = [];

    /// <summary>For a return for correction: the form fields (top-level property names) the citizen must correct.</summary>
    public IReadOnlyList<string> CorrectionFields => _correctionFields;

    private readonly List<string> _correctionFields = [];
    public string? CompletedBy { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? DueAt { get; private set; }
    public DateTimeOffset? CompletedAt { get; private set; }
    public IReadOnlyList<TaskOutcome> Outcomes => _outcomes;

    /// <summary>The process step the task was created by (assignment rules such as "same officer as step X" refer to it).</summary>
    public string? StepId { get; private set; }

    /// <summary>Audit trail: created, claimed, released, assigned, escalated, completed, timed out, cancelled.</summary>
    public IReadOnlyList<TaskEvent> History => _history;

    private readonly List<TaskEvent> _history = [];

    private void Record(string action, DateTimeOffset? at, string? by = null, string? to = null, string? note = null) =>
        _history.Add(new TaskEvent(Guid.CreateVersion7(), action, at ?? DateTimeOffset.UtcNow, by, to, note, _history.Count + 1));

    public void SetStep(string? stepId) => StepId = string.IsNullOrWhiteSpace(stepId) ? null : stepId;

    /// <summary>The service code of the application (for filtering the inbox).</summary>
    public string? ServiceCode { get; private set; }

    /// <summary>The applicant (person or organisation) the task is about, for the inbox.</summary>
    public LocalizedText? ApplicantName { get; private set; }

    /// <summary>Lower-case reference number and applicant names, searched by the inbox.</summary>
    public string SearchText { get; private set; } = string.Empty;

    public void SetApplicant(string? serviceCode, LocalizedText? applicantName)
    {
        ServiceCode = string.IsNullOrWhiteSpace(serviceCode) ? null : serviceCode.Trim();
        ApplicantName = applicantName is { IsEmpty: false } ? applicantName : null;
        SearchText = BuildSearchText(ReferenceNumber, ApplicantName);
    }

    public static string BuildSearchText(string reference, LocalizedText? applicant) =>
        string.Join(' ', new[] { reference }.Concat(applicant?.Values.Values ?? []).Where(v => !string.IsNullOrWhiteSpace(v)))
            .ToLowerInvariant() is var text && text.Length > 400 ? text[..400] : string.Join(' ', new[] { reference }.Concat(applicant?.Values.Values ?? []).Where(v => !string.IsNullOrWhiteSpace(v))).ToLowerInvariant();

    // ---- SLA (see SetSla / ApplySla) ----

    /// <summary>When the task starts showing as "due soon".</summary>
    public DateTimeOffset? WarnAt { get; private set; }

    /// <summary>Queue that takes the task over when it becomes overdue.</summary>
    public string? EscalateTo { get; private set; }

    public DateTimeOffset? WarnedAt { get; private set; }
    public DateTimeOffset? EscalatedAt { get; private set; }

    /// <summary>The queue the task was in before escalation.</summary>
    public string? EscalatedFrom { get; private set; }

    public bool IsActive => Status is HumanTaskStatus.Open or HumanTaskStatus.Claimed;

    public SlaState SlaStateAt(DateTimeOffset now) =>
        DueAt is not { } due || !IsActive ? SlaState.None
        : now >= due ? SlaState.Overdue
        : WarnAt is { } warn && now >= warn ? SlaState.DueSoon
        : SlaState.OnTrack;

    public void SetSla(DateTimeOffset? warnAt, string? escalateTo)
    {
        WarnAt = DueAt is null ? null : warnAt;
        EscalateTo = string.IsNullOrWhiteSpace(escalateTo) || escalateTo.Trim() == Queue ? null : escalateTo.Trim();
    }

    /// <summary>
    /// Records the warning and, once overdue, the escalation: the task moves to <see cref="EscalateTo"/> (if set) and is
    /// released from its assignee. Idempotent. Returns true when something changed.
    /// </summary>
    public bool ApplySla(DateTimeOffset now)
    {
        if (!IsActive || DueAt is not { } due)
        {
            return false;
        }

        var changed = false;
        if (WarnAt is { } warn && now >= warn && WarnedAt is null)
        {
            (WarnedAt, changed) = (now, true);
        }

        if (now >= due && EscalatedAt is null)
        {
            EscalatedAt = now;
            WarnedAt ??= now;
            if (EscalateTo is { } target)
            {
                (EscalatedFrom, Queue) = (Queue, target);
                (Status, AssigneeId, AssigneeName) = (HumanTaskStatus.Open, null, null);
            }

            Record(TaskActions.Escalated, now, to: Queue, note: EscalatedFrom is null ? "overdue" : $"from {EscalatedFrom}");
            Raise(new HumanTaskEscalatedDomainEvent(Id, EscalatedFrom, Queue, now));
            changed = true;
        }

        return changed;
    }

    public static Result<HumanTask> Create(
        Guid id,
        Guid applicationId,
        string referenceNumber,
        LocalizedText serviceName,
        LocalizedText title,
        LocalizedText? instructions,
        string queue,
        IReadOnlyList<TaskOutcome> outcomes,
        string workflowInstanceId,
        DateTimeOffset now,
        DateTimeOffset? dueAt)
    {
        if (string.IsNullOrWhiteSpace(queue))
        {
            return Error.Validation("Tasks.QueueRequired", "A task must belong to a queue (role code).");
        }

        if (title.IsEmpty)
        {
            return Error.Validation("Tasks.TitleRequired", "A task needs a title.");
        }

        if (outcomes.Count == 0)
        {
            return Error.Validation("Tasks.OutcomesRequired", "A task needs at least one outcome.");
        }

        if (outcomes.GroupBy(o => o.Code, StringComparer.OrdinalIgnoreCase).Any(g => g.Count() > 1))
        {
            return Error.Validation("Tasks.DuplicateOutcome", "Outcome codes must be unique.");
        }

        var task = new HumanTask
        {
            Id = id,
            ApplicationId = applicationId,
            ReferenceNumber = referenceNumber,
            ServiceName = serviceName,
            Title = title,
            Instructions = instructions,
            Queue = queue.Trim(),
            WorkflowInstanceId = workflowInstanceId,
            Status = HumanTaskStatus.Open,
            CreatedAt = now,
            DueAt = dueAt,
        };
        task._outcomes.AddRange(outcomes);
        task.Record(TaskActions.Created, now, to: task.Queue);
        task.Raise(new HumanTaskCreatedDomainEvent(task.Id, now));
        return task;
    }

    public Result Claim(string userId, LocalizedText userName, DateTimeOffset? now = null)
    {
        if (Status != HumanTaskStatus.Open)
        {
            return Status == HumanTaskStatus.Claimed && AssigneeId == userId
                ? Result.Success() // idempotent
                : HumanTaskErrors.NotOpen(Status);
        }

        (Status, AssigneeId, AssigneeName) = (HumanTaskStatus.Claimed, userId, userName.IsEmpty ? LocalizedText.Of(("en", userId)) : userName);
        Record(TaskActions.Claimed, now, by: userId);
        return Result.Success();
    }

    /// <summary>Gives a claimed task back to its queue. Only the assignee, unless <paramref name="force"/> (reassign permission).</summary>
    public Result Release(string userId, bool force = false, DateTimeOffset? now = null)
    {
        if (Status != HumanTaskStatus.Claimed)
        {
            return HumanTaskErrors.NotClaimed;
        }

        if (!force && AssigneeId != userId)
        {
            return HumanTaskErrors.NotAssignee;
        }

        var previous = AssigneeId;
        (Status, AssigneeId, AssigneeName) = (HumanTaskStatus.Open, null, null);
        Record(TaskActions.Released, now, by: userId, note: force && previous != userId ? $"released from {previous}" : null);
        return Result.Success();
    }

    /// <summary>
    /// Assigns the task to a specific officer: a supervisor's decision, or an assignment rule of the process (then
    /// <paramref name="by"/> is null and <paramref name="reason"/> says which rule).
    /// </summary>
    public Result Assign(string userId, LocalizedText userName, string? by = null, DateTimeOffset? now = null, string? reason = null)
    {
        if (Status is not (HumanTaskStatus.Open or HumanTaskStatus.Claimed))
        {
            return HumanTaskErrors.NotOpen(Status);
        }

        if (string.IsNullOrWhiteSpace(userId))
        {
            return Error.Validation("Tasks.AssigneeRequired", "An assignee is required.",
                new Dictionary<string, string[]> { ["userId"] = ["An assignee is required."] });
        }

        (Status, AssigneeId, AssigneeName) = (HumanTaskStatus.Claimed, userId, userName.IsEmpty ? LocalizedText.Of(("en", userId)) : userName);
        Record(TaskActions.Assigned, now, by: by, to: userId, note: reason);
        return Result.Success();
    }

    /// <summary>Records why an assignment rule left the task in its queue (e.g. the earlier officer could not be found).</summary>
    public void NoteAssignment(string note, DateTimeOffset now) => Record(TaskActions.AssignmentSkipped, now, note: note);

    public Result Complete(string userId, string outcomeCode, string? note, DateTimeOffset now,
        IReadOnlyList<TaskReason>? reasons = null, IReadOnlyList<string>? correctionFields = null)
    {
        if (Status != HumanTaskStatus.Claimed)
        {
            return HumanTaskErrors.NotClaimed;
        }

        if (AssigneeId != userId)
        {
            return HumanTaskErrors.NotAssignee;
        }

        var outcome = _outcomes.FirstOrDefault(o => string.Equals(o.Code, outcomeCode, StringComparison.OrdinalIgnoreCase));
        if (outcome is null)
        {
            return Error.Validation("Tasks.InvalidOutcome", $"'{outcomeCode}' is not an outcome of this task.",
                new Dictionary<string, string[]> { ["outcome"] = [$"Allowed outcomes: {string.Join(", ", _outcomes.Select(o => o.Code))}."] });
        }

        var trimmedNote = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        if (outcome.RequiresNote && trimmedNote is null)
        {
            return Error.Validation("Tasks.NoteRequired", "A note is required for this outcome.",
                new Dictionary<string, string[]> { ["note"] = ["A note is required for this outcome."] });
        }

        reasons ??= [];
        if (reasons.Count > 0 && outcome.ReasonList is null)
        {
            return Error.Validation("Tasks.ReasonsNotAllowed", "This outcome takes no reasons.",
                new Dictionary<string, string[]> { ["reasons"] = ["This outcome takes no reasons."] });
        }

        if (outcome.ReasonsRequired && reasons.Count == 0)
        {
            return Error.Validation("Tasks.ReasonsRequired", "Choose at least one reason.",
                new Dictionary<string, string[]> { ["reasons"] = ["Choose at least one reason."] });
        }

        var fields = (correctionFields ?? []).Where(f => !string.IsNullOrWhiteSpace(f)).Select(f => f.Trim()).Distinct(StringComparer.Ordinal).ToList();
        if (fields.Count > 0 && !outcome.SelectFields)
        {
            return Error.Validation("Tasks.FieldsNotAllowed", "This outcome does not take fields to correct.",
                new Dictionary<string, string[]> { ["fields"] = ["This outcome does not take fields to correct."] });
        }

        if (fields.Count > 50 || fields.Any(f => f.Length > 100))
        {
            return Error.Validation("Tasks.InvalidFields", "Too many fields, or a field name is too long.",
                new Dictionary<string, string[]> { ["fields"] = ["Up to 50 fields of at most 100 characters."] });
        }

        Status = HumanTaskStatus.Completed;
        Outcome = outcome.Code;
        Note = trimmedNote;
        _reasons.Clear();
        _reasons.AddRange(reasons.DistinctBy(r => r.Code));
        _correctionFields.Clear();
        _correctionFields.AddRange(fields);
        CompletedBy = userId;
        CompletedAt = now;
        Record(TaskActions.Completed, now, by: userId, note: outcome.Code);
        Raise(new HumanTaskCompletedDomainEvent(Id, now));
        return Result.Success();
    }

    /// <summary>The application was cancelled or the workflow stopped.</summary>
    public void Cancel(DateTimeOffset now)
    {
        if (Status is HumanTaskStatus.Open or HumanTaskStatus.Claimed)
        {
            Status = HumanTaskStatus.Cancelled;
            CompletedAt = now;
            Record(TaskActions.Cancelled, now);
        }
    }

    /// <summary>The process stopped waiting for a decision (the step's time-out passed).</summary>
    public void TimeOut(DateTimeOffset now)
    {
        if (IsActive)
        {
            (Status, Outcome, CompletedAt) = (HumanTaskStatus.Cancelled, TimedOutOutcome, now);
            Record(TaskActions.TimedOut, now);
        }
    }

    public const string TimedOutOutcome = "TimedOut";

    public bool IsWorkableBy(IReadOnlySet<string> roleCodes) => roleCodes.Contains(Queue);
}

/// <summary>One entry of a task's audit trail.</summary>
/// <param name="Sequence">Order within the task (events can share a timestamp, e.g. created and assigned at once).</param>
public sealed record TaskEvent(Guid Id, string Action, DateTimeOffset At, string? By, string? To, string? Note, int Sequence = 0);

public static class TaskActions
{
    public const string Created = "Created";
    public const string Claimed = "Claimed";
    public const string Released = "Released";
    public const string Assigned = "Assigned";
    public const string AssignmentSkipped = "AssignmentSkipped";
    public const string Escalated = "Escalated";
    public const string Completed = "Completed";
    public const string TimedOut = "TimedOut";
    public const string Cancelled = "Cancelled";
}

public enum SlaState
{
    None,
    OnTrack,
    DueSoon,
    Overdue,
}

public sealed record HumanTaskEscalatedDomainEvent(Guid TaskId, string? FromQueue, string ToQueue, DateTimeOffset OccurredAt) : DomainEvent(OccurredAt);

public enum HumanTaskStatus
{
    Open,
    Claimed,
    Completed,
    Cancelled,
}

/// <summary>A decision an officer can take. <see cref="Label"/> is multi-language; <see cref="Style"/>: primary | secondary | danger.</summary>
public sealed record TaskOutcome(string Code, LocalizedText Label, bool RequiresNote, string Style = "secondary",
    string? ReasonList = null, bool ReasonsRequired = false, bool SelectFields = false);

/// <summary>A reason the officer picked for a decision: the reference list item's code and its label per language.</summary>
public sealed record TaskReason(string Code, LocalizedText Label);

public sealed record HumanTaskCreatedDomainEvent(Guid TaskId, DateTimeOffset OccurredAt) : DomainEvent(OccurredAt);

public sealed record HumanTaskCompletedDomainEvent(Guid TaskId, DateTimeOffset OccurredAt) : DomainEvent(OccurredAt);

public static class HumanTaskErrors
{
    public static readonly Error NotClaimed = Error.Conflict("Tasks.NotClaimed", "The task must be claimed first.");
    public static readonly Error NotAssignee = Error.Forbidden("Tasks.NotAssignee", "Only the officer the task is assigned to can do this.");
    public static readonly Error NotInQueue = Error.Forbidden("Tasks.NotInQueue", "You are not a member of this task's queue.");

    public static Error NotFound(Guid id) => Error.NotFound("Tasks.NotFound", $"Task '{id}' was not found.");

    public static Error NotOpen(HumanTaskStatus status) => Error.Conflict("Tasks.NotOpen", $"The task is {status} and can no longer be taken.");
}
