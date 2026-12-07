using System.Text.Json;
using System.Text.Json.Serialization;
using Dsp.Platform.Domain.Localization;

namespace Dsp.Workflow.Domain.Processes;

/// <summary>
/// A DSP process: the workflow of a service as designed in the Service Studio. It is the source of truth; the Workflow
/// service compiles it into an engine definition (Elsa today) on publish, so the Studio and saved processes never depend
/// on the engine's own model.
/// <para>
/// A process is a directed graph of <see cref="Steps"/>, entered at <see cref="Start"/>. Each step names the step that
/// follows it (per outcome for tasks and conditions); a missing next step ends the process. Loops are allowed (e.g.
/// "return for correction" going back to review) but must be entered through a single step and must wait for a person
/// on every turn — see <see cref="ProcessValidator"/>.
/// </para>
/// </summary>
public sealed record ProcessDefinition
{
    /// <summary>Version of this JSON format, for future migrations of saved processes.</summary>
    public const int CurrentFormat = 1;

    public int Format { get; init; } = CurrentFormat;

    /// <summary>Stable, lower-case kebab-case id; also the engine's definition id (services reference it).</summary>
    public required string Id { get; init; }

    public required LocalizedText Name { get; init; }

    public LocalizedText? Description { get; init; }

    /// <summary>Id of the first step.</summary>
    public required string Start { get; init; }

    public required IReadOnlyList<ProcessStep> Steps { get; init; }

    /// <summary>
    /// This process's own statuses: names for the stages of its applications ("Awaiting site inspection" under Under
    /// review), with one name for officers and one for applicants. Status steps set them; lists, filters and SLAs keep
    /// working on the fixed stage.
    /// </summary>
    public IReadOnlyList<ProcessStatusDefinition> Statuses { get; init; } = [];

    public ProcessStatusDefinition? FindStatus(string? code) => code is null ? null : Statuses.FirstOrDefault(s => s.Code == code);

    public ProcessStep? FindStep(string? id) => id is null ? null : Steps.FirstOrDefault(s => s.Id == id);
}

/// <summary>A status of one process, shown under a fixed stage (one of <see cref="ProcessStatuses.Settable"/>).</summary>
public sealed record ProcessStatusDefinition
{
    /// <summary>Kebab-case, unique in the process (e.g. awaiting-inspection).</summary>
    public required string Code { get; init; }

    /// <summary>The fixed stage it belongs to (UnderReview, Approved…).</summary>
    public required string Stage { get; init; }

    /// <summary>Shown to officers (back office lists, history).</summary>
    public required LocalizedText InternalName { get; init; }

    /// <summary>Shown to the applicant (portal, notifications).</summary>
    public required LocalizedText ExternalName { get; init; }
}

/// <summary>Outgoing edge of a step: leaving through <paramref name="Port"/> continues at <paramref name="Target"/> (null = end).</summary>
public sealed record StepTransition(string Port, string? Target);

/// <summary>Port names shared by the format and the compiled engine definition.</summary>
public static class StepPorts
{
    /// <summary>The single exit of steps that just do something and continue.</summary>
    public const string Done = "Done";
    public const string True = "True";
    public const string False = "False";

    /// <summary>Exits of a <see cref="JoinStep"/> in <see cref="JoinMode.Vote"/> mode.</summary>
    public const string Approved = "Approved";
    public const string Rejected = "Rejected";

    /// <summary>Taken when a step's time-out passes before it finished (payment not made, no resubmission, task not decided).</summary>
    public const string TimedOut = "TimedOut";

    /// <summary>Taken when a call to an external system failed (unreachable, timed out or an error status).</summary>
    public const string Failed = "Failed";
}

/// <summary>
/// An amount of time. Working units follow the working calendar (working days, working hours and holidays, managed in the
/// back office); plain hours and days are calendar time.
/// </summary>
public sealed record ProcessDuration(int Amount, DurationUnit Unit)
{
    public override string ToString() => $"{Amount} {Unit}";
}

[JsonConverter(typeof(CamelCaseEnumConverter<DurationUnit>))]
public enum DurationUnit
{
    Hours,
    Days,
    WorkingHours,
    WorkingDays,
}

/// <summary>
/// How a task is assigned. <see cref="AssignmentRule.SameOfficerAs"/>: the officer who completed <see cref="Step"/> for
/// this application (it may be the step itself, e.g. the same reviewer after a correction).
/// <see cref="AssignmentRule.LeaderOf"/>: a team leader of the queue that handled <see cref="Step"/> (the least busy one).
/// </summary>
public sealed record TaskAssignment
{
    public AssignmentRule Rule { get; init; } = AssignmentRule.Queue;

    /// <summary>The task step the rule refers to.</summary>
    public string? Step { get; init; }
}

[JsonConverter(typeof(CamelCaseEnumConverter<AssignmentRule>))]
public enum AssignmentRule
{
    Queue,
    SameOfficerAs,
    LeaderOf,
}

/// <summary>A task's service level: when it is due, when to warn, and which queue takes it over when it is overdue.</summary>
public sealed record TaskSla
{
    public required ProcessDuration Due { get; init; }

    /// <summary>Warn this long before the due time (the task shows as "due soon").</summary>
    public ProcessDuration? WarnBefore { get; init; }

    /// <summary>Role code whose queue takes the task over when it becomes overdue (it is released from its assignee).</summary>
    public string? EscalateTo { get; init; }
}

[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(StatusStep), "status")]
[JsonDerivedType(typeof(PaymentStep), "payment")]
[JsonDerivedType(typeof(TaskStep), "task")]
[JsonDerivedType(typeof(WaitForResubmissionStep), "waitForResubmission")]
[JsonDerivedType(typeof(NotificationStep), "notification")]
[JsonDerivedType(typeof(ConditionStep), "condition")]
[JsonDerivedType(typeof(ParallelStep), "parallel")]
[JsonDerivedType(typeof(JoinStep), "join")]
[JsonDerivedType(typeof(RegistryStep), "registry")]
[JsonDerivedType(typeof(WaitStep), "wait")]
[JsonDerivedType(typeof(RestStep), "rest")]
[JsonDerivedType(typeof(CertificateStep), "certificate")]
public abstract record ProcessStep
{
    /// <summary>Lower-case kebab-case, unique within the process.</summary>
    public required string Id { get; init; }

    /// <summary>Optional caption shown on the Studio canvas.</summary>
    public LocalizedText? Label { get; init; }

    /// <summary>Studio canvas position; ignored by the engine.</summary>
    public StepPosition? Position { get; init; }

    [JsonIgnore]
    public abstract IReadOnlyList<StepTransition> Transitions { get; }

    /// <summary>True when the step suspends the process until a person acts (so a loop through it cannot spin).</summary>
    [JsonIgnore]
    public virtual bool WaitsForPerson => false;
}

public sealed record StepPosition(double X, double Y);

/// <summary>Sets the application status the citizen and officers see.</summary>
public sealed record StatusStep : ProcessStep
{
    public required string Status { get; init; }

    /// <summary>One of the process's own <see cref="ProcessDefinition.Statuses"/> (its stage must be <see cref="Status"/>); null = the stage's standard name.</summary>
    public string? StatusCode { get; init; }

    /// <summary>Copies the note of the most recently completed task (e.g. the rejection reason) into the status history.</summary>
    public bool IncludeTaskNote { get; init; }

    public string? Next { get; init; }

    public override IReadOnlyList<StepTransition> Transitions => [new(StepPorts.Done, Next)];
}

/// <summary>
/// Asks the applicant to pay and waits until they have. Skipped (continues immediately) when the amount is zero,
/// so it is safe for services whose fee may be zero.
/// </summary>
public sealed record PaymentStep : ProcessStep
{
    /// <summary>Amount to charge; null = the service fee the citizen applied under.</summary>
    public decimal? Amount { get; init; }

    /// <summary>ISO 4217 code; null = the service currency.</summary>
    public string? Currency { get; init; }

    /// <summary>Give up waiting for the payment after this long and continue at <see cref="OnTimeout"/> (e.g. cancel the application).</summary>
    public ProcessDuration? Timeout { get; init; }

    public string? OnTimeout { get; init; }

    /// <summary>
    /// Path of a number in the application data to multiply the amount by, e.g. "renewal/years" for a fee per year or
    /// "branches/count" for a fee per branch. Slash-separated; missing or empty counts as 1.
    /// </summary>
    public string? QuantityField { get; init; }

    public string? Next { get; init; }

    public override IReadOnlyList<StepTransition> Transitions => Timeouts.With([new(StepPorts.Done, Next)], Timeout, OnTimeout);
}

/// <summary>Puts a task in the back-office inbox of a role and waits for an officer's decision; each outcome continues separately.</summary>
public sealed record TaskStep : ProcessStep
{
    public required LocalizedText Title { get; init; }

    public LocalizedText? Instructions { get; init; }

    /// <summary>Role code whose members can claim and complete the task.</summary>
    public required string Queue { get; init; }

    /// <summary>Legacy SLA in calendar hours (use <see cref="Sla"/>); sets the task's due date.</summary>
    public int? DueInHours { get; init; }

    /// <summary>Service level: due time (working or calendar time), warning and escalation. The task stays open when overdue.</summary>
    public TaskSla? Sla { get; init; }

    /// <summary>Who gets the task: the queue (default), or an officer chosen by a rule; falls back to the queue when the rule finds nobody.</summary>
    public TaskAssignment? Assignment { get; init; }

    /// <summary>Stop waiting for a decision after this long: the task is cancelled and the process continues at <see cref="OnTimeout"/>.</summary>
    public ProcessDuration? Timeout { get; init; }

    public string? OnTimeout { get; init; }

    public required IReadOnlyList<TaskStepOutcome> Outcomes { get; init; }

    public override IReadOnlyList<StepTransition> Transitions =>
        Timeouts.With([.. Outcomes.Select(o => new StepTransition(o.Code, o.Next))], Timeout, OnTimeout);

    public override bool WaitsForPerson => true;
}

/// <summary>A decision the officer can take. <see cref="Style"/>: primary | secondary | danger.</summary>
public sealed record TaskStepOutcome
{
    public required string Code { get; init; }

    public required LocalizedText Label { get; init; }

    public bool RequiresNote { get; init; }

    /// <summary>
    /// Code of a reference list (e.g. "rejection-reasons") the officer picks the reasons for this decision from. The
    /// chosen reasons reach the citizen in their language with the next status that includes the task note.
    /// </summary>
    public string? ReasonList { get; init; }

    /// <summary>At least one reason must be picked (needs <see cref="ReasonList"/>).</summary>
    public bool ReasonsRequired { get; init; }

    /// <summary>
    /// The officer chooses which parts of the form the citizen must correct (for "return for correction"): only those
    /// can change when the citizen resubmits. Without a choice the whole form stays editable.
    /// </summary>
    public bool SelectFields { get; init; }

    public string Style { get; init; } = "secondary";

    public string? Next { get; init; }
}

/// <summary>Waits until the citizen corrects and resubmits the application.</summary>
public sealed record WaitForResubmissionStep : ProcessStep
{
    public string? Next { get; init; }

    /// <summary>Give up waiting after this long and continue at <see cref="OnTimeout"/> (e.g. cancel the application).</summary>
    public ProcessDuration? Timeout { get; init; }

    public string? OnTimeout { get; init; }

    public override IReadOnlyList<StepTransition> Transitions => Timeouts.With([new(StepPorts.Done, Next)], Timeout, OnTimeout);

    public override bool WaitsForPerson => true;
}

/// <summary>Waits for a period (calendar or working time), then continues — e.g. a cooling-off period or a reminder loop.</summary>
public sealed record WaitStep : ProcessStep
{
    public required ProcessDuration Duration { get; init; }

    public string? Next { get; init; }

    public override IReadOnlyList<StepTransition> Transitions => [new(StepPorts.Done, Next)];

    /// <summary>A loop through a wait cannot spin: every turn takes at least the duration.</summary>
    public override bool WaitsForPerson => true;
}

[JsonConverter(typeof(CamelCaseEnumConverter<RestMethod>))]
public enum RestMethod
{
    Get,
    Post,
    Put,
}

/// <summary>
/// Calls an external system through a connector (managed in the back office) and saves the answer
/// (<c>{ status, ok, body }</c>) for later conditions (fact "stepResult"). Any failure goes to <see cref="OnError"/>, so a
/// failed call is never silently ignored.
/// </summary>
public sealed record RestStep : ProcessStep
{
    public required string Connector { get; init; }

    public RestMethod Method { get; init; } = RestMethod.Get;

    /// <summary>Appended to the connector's base URL; may contain {field:…} / {fact:…} placeholders (URL-escaped).</summary>
    public required string Path { get; init; }

    /// <summary>POST/PUT: a JSON body; string values may contain placeholders.</summary>
    public System.Text.Json.Nodes.JsonObject? Body { get; init; }

    /// <summary>Error statuses that still count as an answer (e.g. 404 = "no such licence"), so conditions can test them.</summary>
    public IReadOnlyList<int>? AcceptStatuses { get; init; }

    /// <summary>
    /// Extra attempts after a transient failure (no answer, time-out, 408, 429, 502, 503, 504), waiting 2, 4, 8… seconds
    /// (at most 30, or the system's Retry-After up to 60). 0 to 5; leave 0 for calls that are not safe to repeat.
    /// </summary>
    public int Retries { get; init; }

    public const int MaxRetries = 5;

    public string? Next { get; init; }

    public string? OnError { get; init; }

    public override IReadOnlyList<StepTransition> Transitions => [new(StepPorts.Done, Next), new(StepPorts.Failed, OnError)];
}

/// <summary>
/// Issues a certificate from a layout (managed in the back office) with the application's data, and continues. The PDF is
/// attached to the application and can be verified publicly with its QR code. For licences and other records, set the
/// layout on the record type instead: the certificate then carries the record's number and expiry.
/// </summary>
public sealed record CertificateStep : ProcessStep
{
    public required string Template { get; init; }

    public string? Next { get; init; }

    public override IReadOnlyList<StepTransition> Transitions => [new(StepPorts.Done, Next)];
}

internal static class Timeouts
{
    /// <summary>Adds the <see cref="StepPorts.TimedOut"/> exit when the step has a time-out.</summary>
    public static IReadOnlyList<StepTransition> With(IReadOnlyList<StepTransition> transitions, ProcessDuration? timeout, string? onTimeout) =>
        timeout is null ? transitions : [.. transitions, new StepTransition(StepPorts.TimedOut, onTimeout)];
}

/// <summary>Sends a multi-language notification to the applicant, or to every representative of the organisation applied for.</summary>
public sealed record NotificationStep : ProcessStep
{
    /// <summary>Notification type code managed in the back office (icon, tone, channels).</summary>
    public string NotificationType { get; init; } = "General";

    /// <summary>Who receives it. <see cref="NotificationAudience.Representatives"/> falls back to the applicant when the application is not for an organisation.</summary>
    public NotificationAudience Audience { get; init; } = NotificationAudience.Applicant;

    public required LocalizedText Title { get; init; }

    public required LocalizedText Body { get; init; }

    public string? Next { get; init; }

    public override IReadOnlyList<StepTransition> Transitions => [new(StepPorts.Done, Next)];
}

[JsonConverter(typeof(CamelCaseEnumConverter<NotificationAudience>))]
public enum NotificationAudience
{
    Applicant,
    Representatives,
}

/// <summary>
/// Acts on the registry: issues a new item (licence, branch, certificate…) to whoever the application is for — the
/// organisation when applied on its behalf, otherwise the applicant — or renews, amends or changes the status of the item
/// the application is about. The item's data is the application's current data.
/// </summary>
public sealed record RegistryStep : ProcessStep
{
    public required RegistryAction Action { get; init; }

    /// <summary>Item type code (issue only), e.g. "trade-licence".</summary>
    public string? ItemType { get; init; }

    /// <summary>Issue only: the new item belongs to the item the application is about (e.g. a branch under its licence).</summary>
    public bool UnderSubjectItem { get; init; }

    /// <summary>Issue / renew: the term in months; null = the item type's default validity.</summary>
    public int? Months { get; init; }

    /// <summary>
    /// Issue / renew: path of a number in the application data giving the term chosen by the applicant (e.g.
    /// "renewal/years"), in <see cref="TermUnit"/>. Overrides <see cref="Months"/> when present. The Registry enforces the
    /// item type's maximum term — also cap the form field (JSON Schema "maximum") so applicants cannot ask for more.
    /// </summary>
    public string? TermField { get; init; }

    public TermUnit TermUnit { get; init; } = TermUnit.Years;

    /// <summary>Status changes: reason recorded in the item's history (the last task note is used when empty).</summary>
    public string? Note { get; init; }

    /// <summary>
    /// Transfer ownership only: the role the previous owner keeps (a role code of the entity type, not an owner role);
    /// null removes them from the entity.
    /// </summary>
    public string? PreviousOwnerRole { get; init; }

    public string? Next { get; init; }

    public override IReadOnlyList<StepTransition> Transitions => [new(StepPorts.Done, Next)];
}

[JsonConverter(typeof(CamelCaseEnumConverter<TermUnit>))]
public enum TermUnit
{
    Years,
    Months,
}

[JsonConverter(typeof(CamelCaseEnumConverter<RegistryAction>))]
public enum RegistryAction
{
    Issue,
    Renew,
    Amend,
    Suspend,
    Resume,
    Revoke,
    Cancel,

    /// <summary>Registers the entity described by an entity registration application (the applicant becomes its main representative).</summary>
    RegisterEntity,

    /// <summary>Adds the person in the application data (person/emiratesId, representative/roleCode…) to the entity the application is for.</summary>
    AddRepresentative,

    /// <summary>Removes the person in the application data (person/emiratesId) from the entity the application is for.</summary>
    RemoveRepresentative,

    /// <summary>Makes the person in the application data (person/emiratesId) the owner of the entity the application is for.</summary>
    TransferOwnership,
}

/// <summary>Branches on a fact about the application.</summary>
public sealed record ConditionStep : ProcessStep
{
    /// <summary>A single condition (the original shape). Use <see cref="Conditions"/> for several.</summary>
    public ProcessCondition? Condition { get; init; }

    /// <summary>Several conditions, combined by <see cref="Match"/>.</summary>
    public IReadOnlyList<ProcessCondition>? Conditions { get; init; }

    public ConditionMatch Match { get; init; } = ConditionMatch.All;

    /// <summary>The conditions to evaluate, whichever shape was used.</summary>
    [JsonIgnore]
    public IReadOnlyList<ProcessCondition> AllConditions =>
        Conditions is { Count: > 0 } list ? list : Condition is { } single ? [single] : [];

    public string? Then { get; init; }

    public string? Else { get; init; }

    public override IReadOnlyList<StepTransition> Transitions => [new(StepPorts.True, Then), new(StepPorts.False, Else)];
}

[JsonConverter(typeof(CamelCaseEnumConverter<ConditionMatch>))]
public enum ConditionMatch
{
    /// <summary>Every condition must hold (AND).</summary>
    All,

    /// <summary>At least one condition must hold (OR).</summary>
    Any,
}

/// <summary>
/// <c>&lt;fact&gt; &lt;operator&gt; &lt;value&gt;</c>, e.g. <c>fee greaterThan 0</c>. See <see cref="ProcessFacts"/>.
/// Fact "field" tests the application data at <see cref="Field"/> (e.g. "renewal/years"); fact "taskOutcome" tests the
/// outcome of the latest completed task of <see cref="Step"/>.
/// </summary>
public sealed record ProcessCondition(string Fact, ConditionOperator Operator, string? Value = null)
{
    /// <summary>Path of the value in the application data (fact "field"), slash-separated.</summary>
    public string? Field { get; init; }

    /// <summary>The task step whose outcome is tested (fact "taskOutcome").</summary>
    public string? Step { get; init; }
}

[JsonConverter(typeof(CamelCaseEnumConverter<ConditionOperator>))]
public enum ConditionOperator
{
    Equal,
    NotEqual,
    GreaterThan,
    GreaterThanOrEqual,
    LessThan,
    LessThanOrEqual,

    /// <summary>A list contains the value, or a text contains it (case-insensitive).</summary>
    Contains,

    /// <summary>Has a value (not missing, not empty).</summary>
    IsSet,

    /// <summary>Missing or empty.</summary>
    IsNotSet,
}

public enum FactKind
{
    Number,
    Text,

    /// <summary>A form field: number, date, true/false, text or list — compared by what the values look like.</summary>
    Any,
}

/// <summary>
/// The facts conditions can test. Each maps to a workflow start input (see the Application layer's WorkflowInputKeys),
/// so the engine can evaluate it without calling other services.
/// </summary>
public static class ProcessFacts
{
    public sealed record Fact(string Code, string InputKey, FactKind Kind, LocalizedText Name);

    public static readonly IReadOnlyList<Fact> All =
    [
        new("fee", "Fee", FactKind.Number, LocalizedText.Of(("en", "Service fee"), ("ar", "رسوم الخدمة"))),
        new("currency", "Currency", FactKind.Text, LocalizedText.Of(("en", "Currency"), ("ar", "العملة"))),
        new("serviceCode", "ServiceCode", FactKind.Text, LocalizedText.Of(("en", "Service code"), ("ar", "رمز الخدمة"))),
        new("applicantType", "ApplicantType", FactKind.Text, LocalizedText.Of(("en", "Applying for (person or organization)"), ("ar", "مقدم الطلب (فرد أو منشأة)"))),
        new("hasSubjectItem", "HasSubjectItem", FactKind.Text, LocalizedText.Of(("en", "About an existing item (true or false)"), ("ar", "يتعلق بسجل قائم (true أو false)"))),
        new(FieldFact, "", FactKind.Any, LocalizedText.Of(("en", "A form field"), ("ar", "حقل في النموذج"))),
        new(TaskOutcomeFact, "", FactKind.Text, LocalizedText.Of(("en", "The outcome of a task step"), ("ar", "نتيجة خطوة مهمة"))),
        new(StepResultFact, "", FactKind.Any, LocalizedText.Of(("en", "The answer of an external call"), ("ar", "رد استدعاء نظام خارجي"))),
    ];

    public const string FieldFact = "field";
    public const string TaskOutcomeFact = "taskOutcome";
    public const string StepResultFact = "stepResult";

    public static Fact? Find(string? code) => All.FirstOrDefault(f => string.Equals(f.Code, code, StringComparison.Ordinal));

    public static bool IsAllowed(FactKind kind, ConditionOperator op) => kind switch
    {
        FactKind.Any => true,
        FactKind.Number => op is not ConditionOperator.Contains,
        _ => op is ConditionOperator.Equal or ConditionOperator.NotEqual or ConditionOperator.Contains or ConditionOperator.IsSet or ConditionOperator.IsNotSet,
    };

    /// <summary>Operators that need no value.</summary>
    public static bool NeedsValue(ConditionOperator op) => op is not (ConditionOperator.IsSet or ConditionOperator.IsNotSet);
}

/// <summary>Application statuses a process may set. Submitted belongs to the citizen; a process may cancel (e.g. after a time-out).</summary>
public static class ProcessStatuses
{
    public static readonly IReadOnlyList<string> Settable = ["PendingPayment", "UnderReview", "ReturnedForCorrection", "Approved", "Rejected", "Cancelled"];

    /// <summary>Cancelled lets a process close an application itself, e.g. unpaid or not corrected in time.</summary>
    public static readonly IReadOnlyList<string> Final = ["Approved", "Rejected", "Cancelled"];
}

/// <summary>Enums in the process JSON are camelCase like every other name in the format.</summary>
public sealed class CamelCaseEnumConverter<TEnum>() : JsonStringEnumConverter<TEnum>(JsonNamingPolicy.CamelCase, allowIntegerValues: false)
    where TEnum : struct, Enum;

/// <summary>
/// Starts several branches at the same time (e.g. legal, finance and security review in parallel). Each branch is a chain
/// of steps that must end at <see cref="Join"/>, where the process waits according to the join's rule. Branches may
/// contain tasks, notifications, conditions and nested parallels; status, payment and wait-for-resubmission steps belong
/// outside, because an application has one status at a time.
/// </summary>
public sealed record ParallelStep : ProcessStep
{
    public required IReadOnlyList<ParallelBranch> Branches { get; init; }

    /// <summary>Id of the <see cref="JoinStep"/> that closes this parallel block.</summary>
    public required string Join { get; init; }

    public override IReadOnlyList<StepTransition> Transitions => [.. Branches.Select(b => new StepTransition(b.Id, b.Next))];
}

/// <summary>A branch of a <see cref="ParallelStep"/>; <see cref="Next"/> is its first step (or the join itself for an empty branch).</summary>
public sealed record ParallelBranch
{
    /// <summary>Lower-case kebab-case, unique within the parallel step.</summary>
    public required string Id { get; init; }

    public LocalizedText? Label { get; init; }

    public string? Next { get; init; }
}

/// <summary>When a <see cref="JoinStep"/> lets the process continue.</summary>
[JsonConverter(typeof(CamelCaseEnumConverter<JoinMode>))]
public enum JoinMode
{
    /// <summary>When every branch has finished.</summary>
    All,

    /// <summary>As soon as one branch finishes; the others are cancelled.</summary>
    Any,

    /// <summary>When <see cref="JoinStep.Count"/> branches have finished; the others are cancelled.</summary>
    Count,

    /// <summary>
    /// Counts each branch's last officer decision: <see cref="JoinStep.ApproveOutcomes"/> are approvals. Continues through
    /// "Approved" once <see cref="JoinStep.Required"/> approvals are reached, or "Rejected" as soon as that is no longer
    /// possible; unfinished branches are cancelled. Rejection notes are carried to the next status step.
    /// </summary>
    Vote,
}

/// <summary>Closes a <see cref="ParallelStep"/>: waits for its branches according to <see cref="Mode"/>.</summary>
public sealed record JoinStep : ProcessStep
{
    public JoinMode Mode { get; init; } = JoinMode.All;

    /// <summary><see cref="JoinMode.Count"/>: how many branches must finish.</summary>
    public int? Count { get; init; }

    /// <summary><see cref="JoinMode.Vote"/>: outcome codes that count as approval (e.g. "Approve").</summary>
    public IReadOnlyList<string>? ApproveOutcomes { get; init; }

    /// <summary><see cref="JoinMode.Vote"/>: approvals needed; null = every branch (unanimous).</summary>
    public int? Required { get; init; }

    /// <summary>Next step for all / any / count.</summary>
    public string? Next { get; init; }

    /// <summary><see cref="JoinMode.Vote"/>: next step when enough approvals were reached.</summary>
    public string? Approved { get; init; }

    /// <summary><see cref="JoinMode.Vote"/>: next step when enough approvals can no longer be reached.</summary>
    public string? Rejected { get; init; }

    public override IReadOnlyList<StepTransition> Transitions => Mode == JoinMode.Vote
        ? [new(StepPorts.Approved, Approved), new(StepPorts.Rejected, Rejected)]
        : [new(StepPorts.Done, Next)];
}
