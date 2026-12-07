namespace Dsp.Contracts.Workflow;

// Commands issued by workflow activities to the services that own the data.
// Each is idempotent on the receiving side (keyed by ApplicationId / CommandId).

/// <summary>
/// Sets the application's status (Applications service). Status is one of the Applications status names.
/// <paramref name="Reasons"/>: the reasons the officer picked from a reference list (labels as they read at the decision);
/// <paramref name="CorrectionFields"/>: when returned for correction, the form fields (top-level property names) the
/// citizen may change; null or empty = the whole form. <paramref name="Label"/>: the process's own status under the stage, if any.
/// </summary>
public sealed record SetApplicationStatus(
    Guid CommandId,
    Guid ApplicationId,
    string Status,
    string? Note,
    string ActorId,
    DateTimeOffset RequestedAt,
    IReadOnlyList<DecisionReason>? Reasons = null,
    IReadOnlyList<string>? CorrectionFields = null,
    ApplicationStatusLabel? Label = null);

/// <summary>
/// A process's own status shown under the fixed stage: its code and its names for officers (<paramref name="Internal"/>)
/// and applicants (<paramref name="External"/>), per language.
/// </summary>
public sealed record ApplicationStatusLabel(string Code, IReadOnlyDictionary<string, string> Internal, IReadOnlyDictionary<string, string> External);

/// <summary>A reason chosen from a reference list (e.g. rejection reasons): its code and its label in every language.</summary>
public sealed record DecisionReason(string Code, IReadOnlyDictionary<string, string> Label);

/// <summary>Asks the Payments service to create a payment request for the application.</summary>
public sealed record RequestApplicationPayment(
    Guid ApplicationId,
    string ReferenceNumber,
    string PayerId,
    decimal Amount,
    string Currency,
    DateTimeOffset RequestedAt)
{
    /// <summary>Set for an application made on behalf of an organisation: its representatives authorised for the service may pay.</summary>
    public Guid? OrganizationId { get; init; }

    public string? ServiceCode { get; init; }
}

/// <summary>A workflow instance started for an application.</summary>
public sealed record ApplicationWorkflowStarted(Guid ApplicationId, string WorkflowDefinitionId, string WorkflowInstanceId, DateTimeOffset StartedAt);

/// <summary>A human task was created (e.g. notify the queue's officers).</summary>
public sealed record HumanTaskCreated(Guid TaskId, Guid ApplicationId, string ReferenceNumber, string Queue, IReadOnlyDictionary<string, string> Title, DateTimeOffset CreatedAt);

/// <summary>An officer completed a human task with an outcome (audit trail).</summary>
public sealed record HumanTaskCompleted(Guid TaskId, Guid ApplicationId, string Outcome, string? Note, string CompletedBy, DateTimeOffset CompletedAt);

/// <summary>
/// A Service Studio process was published (or re-activated) and can be referenced by services as their workflow
/// definition id. <see cref="Name"/> is { "&lt;language&gt;": "&lt;text&gt;" }.
/// </summary>
public sealed record ProcessPublished(string ProcessId, int Version, IReadOnlyDictionary<string, string> Name, DateTimeOffset PublishedAt);

/// <summary>A process was deactivated: new applications cannot start it (running ones continue).</summary>
public sealed record ProcessDeactivated(string ProcessId, DateTimeOffset DeactivatedAt);

/// <summary>
/// Code-first workflows the platform always provides (never published as processes). A service that names no workflow
/// runs <see cref="DefaultApproval"/>.
/// </summary>
public static class PlatformWorkflows
{
    public const string DefaultApproval = "dsp-default-approval";

    public static readonly IReadOnlyList<PlatformWorkflow> All =
    [
        new(DefaultApproval,
            new Dictionary<string, string> { ["en"] = "Default approval (platform)", ["ar"] = "الموافقة الافتراضية (المنصة)" },
            new Dictionary<string, string>
            {
                ["en"] = "Payment when a fee is due, then officer review with approve, reject or return for correction.",
                ["ar"] = "الدفع عند وجود رسوم، ثم مراجعة الموظف بالموافقة أو الرفض أو الإعادة للتعديل.",
            }),
    ];

    public static bool IsPlatform(string? id) => All.Any(w => w.Id == id);
}

public sealed record PlatformWorkflow(string Id, IReadOnlyDictionary<string, string> Name, IReadOnlyDictionary<string, string> Description);
