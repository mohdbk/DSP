using Dsp.Workflow.Domain.Processes;
using Dsp.Workflow.Domain.Tasks;

namespace Dsp.Workflow.Application.Abstractions;

public interface IHumanTaskRepository
{
    /// <summary>Read-only query over all tasks, for lists (see <see cref="Dsp.Platform.Application.Lists.IListExecutor"/>).</summary>
    IQueryable<HumanTask> Query();

    /// <summary>Open (open or claimed), unassigned and overdue task counts per queue.</summary>
    Task<IReadOnlyDictionary<string, QueueWorkload>> WorkloadByQueueAsync(DateTimeOffset now, CancellationToken cancellationToken);

    Task<HumanTask?> GetAsync(Guid id, CancellationToken cancellationToken);
    Task<(IReadOnlyList<HumanTask> Items, int TotalCount)> SearchAsync(HumanTaskSearchCriteria criteria, CancellationToken cancellationToken);
    Task<IReadOnlyList<HumanTask>> ListActiveByApplicationAsync(Guid applicationId, CancellationToken cancellationToken);

    /// <summary>The latest task created by <paramref name="stepId"/> for the application (only completed ones when asked).</summary>
    Task<HumanTask?> FindLatestForStepAsync(Guid applicationId, string stepId, bool completedOnly, CancellationToken cancellationToken);

    /// <summary>How many open tasks are assigned to the officer (for picking the least busy team leader).</summary>
    Task<int> CountActiveAssignedAsync(string userId, CancellationToken cancellationToken);

    Task<IReadOnlyList<HumanTask>> GetManyAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken);

    /// <summary>Queues that have tasks (for the queue settings screen).</summary>
    Task<IReadOnlyList<string>> ListQueuesAsync(CancellationToken cancellationToken);

    /// <summary>Active tasks whose warning or due time has passed but has not been applied yet (tracked).</summary>
    Task<IReadOnlyList<HumanTask>> ListSlaDueAsync(DateTimeOffset now, int take, CancellationToken cancellationToken);
    void Add(HumanTask task);
}

public sealed record HumanTaskSearchCriteria(
    string? AssigneeId,
    IReadOnlyCollection<string>? Queues,
    HumanTaskStatus? Status,
    Guid? ApplicationId,
    int Page,
    int PageSize,
    SlaState? Sla = null,
    DateTimeOffset? Now = null);

/// <summary>
/// Port to the workflow engine (Elsa). The application layer never touches Elsa types directly,
/// so the engine can be upgraded or replaced behind this interface.
/// </summary>
public interface IWorkflowEngine
{
    /// <summary>Starts the workflow for an application (idempotent per application). Returns the workflow instance id.</summary>
    Task<string> StartApplicationWorkflowAsync(string definitionId, Guid applicationId, IReadOnlyDictionary<string, object> input, CancellationToken cancellationToken);

    Task ResumeHumanTaskAsync(Guid taskId, CancellationToken cancellationToken);

    Task SignalPaymentCompletedAsync(Guid applicationId, CancellationToken cancellationToken);

    Task SignalResubmittedAsync(Guid applicationId, CancellationToken cancellationToken);

    Task CancelApplicationWorkflowsAsync(Guid applicationId, CancellationToken cancellationToken);

    /// <summary>Resumes the step waiting on the timer (a wait step or a step's time-out).</summary>
    Task FireTimerAsync(Guid timerId, CancellationToken cancellationToken);
}

public interface IQueueSettingsRepository
{
    Task<Dsp.Workflow.Domain.Tasks.QueueSettings?> GetAsync(string queue, CancellationToken cancellationToken);
    Task<IReadOnlyList<Dsp.Workflow.Domain.Tasks.QueueSettings>> ListAsync(CancellationToken cancellationToken);
    void Add(Dsp.Workflow.Domain.Tasks.QueueSettings settings);
}

public sealed record QueueWorkload(int Open, int Unassigned, int Overdue);

/// <summary>The working calendar (one, stored in the database; a default is created on first use).</summary>
public interface IWorkingCalendarRepository
{
    Task<Dsp.Workflow.Domain.Calendar.WorkingCalendar> GetOrCreateAsync(CancellationToken cancellationToken);
}

public interface IWorkflowTimerRepository
{
    Task<Dsp.Workflow.Domain.Timers.WorkflowTimer?> GetAsync(Guid id, CancellationToken cancellationToken);
    Task<IReadOnlyList<Dsp.Workflow.Domain.Timers.WorkflowTimer>> ListDueAsync(DateTimeOffset now, int take, CancellationToken cancellationToken);

    /// <summary>Marks a pending timer fired, atomically: true for exactly one caller even across instances.</summary>
    Task<bool> TryFireAsync(Guid id, DateTimeOffset now, CancellationToken cancellationToken);
    void Add(Dsp.Workflow.Domain.Timers.WorkflowTimer timer);
}

/// <summary>
/// Port that turns a DSP process (the Service Studio's format) into a runnable engine definition. Deploying publishes a new
/// engine version under the process id; running instances keep the version they started on.
/// </summary>
public interface IProcessDeployer
{
    /// <summary>Compiles and publishes a validated process. Returns the engine's version number for the deployment.</summary>
    Task<ProcessDeployment> DeployAsync(ProcessDefinition process, CancellationToken cancellationToken);

    /// <summary>Stops new applications from starting the process (running instances continue). No-op when it was never deployed.</summary>
    Task RetractAsync(string processId, CancellationToken cancellationToken);
}

public sealed record ProcessDeployment(string DefinitionId, int EngineVersion);

/// <summary>
/// The latest data of each application with a running workflow (kept from ApplicationSubmitted / ApplicationResubmitted),
/// so steps can use it without calling the Applications module — e.g. what an issued licence certifies.
/// </summary>
public interface IApplicationDataStore
{
    Task<string?> GetAsync(Guid applicationId, CancellationToken cancellationToken);

    /// <summary>Stages the data; saved with the unit of work.</summary>
    Task SetAsync(Guid applicationId, string data, DateTimeOffset now, CancellationToken cancellationToken);
}

public interface IProcessRepository
{
    Task<WorkflowProcess?> GetAsync(string id, CancellationToken cancellationToken);
    Task<IReadOnlyList<WorkflowProcess>> ListAsync(CancellationToken cancellationToken);
    Task<bool> ExistsAsync(string id, CancellationToken cancellationToken);
    void Add(WorkflowProcess process);
}

/// <summary>Names of the workflow input values every DSP application workflow receives.</summary>
public static class WorkflowInputKeys
{
    public const string ApplicationId = "ApplicationId";
    public const string ReferenceNumber = "ReferenceNumber";
    public const string ServiceId = "ServiceId";
    public const string ServiceVersion = "ServiceVersion";
    public const string ServiceCode = "ServiceCode";
    /// <summary>JSON object { "&lt;language&gt;": "&lt;text&gt;" }.</summary>
    public const string ServiceName = "ServiceName";
    public const string Fee = "Fee";
    public const string Currency = "Currency";
    public const string ApplicantUserId = "ApplicantUserId";
    /// <summary>JSON object { "&lt;language&gt;": "&lt;text&gt;" }.</summary>
    public const string ApplicantName = "ApplicantName";
    public const string ApplicantEmiratesId = "ApplicantEmiratesId";
    public const string ApplicantEmail = "ApplicantEmail";

    /// <summary>"person" or "organization": who the application is for.</summary>
    public const string ApplicantType = "ApplicantType";
    public const string OrganizationId = "OrganizationId";
    public const string OrganizationVersion = "OrganizationVersion";
    /// <summary>JSON object { "&lt;language&gt;": "&lt;text&gt;" }.</summary>
    public const string OrganizationName = "OrganizationName";
    /// <summary>The registry item the application is about (empty when none).</summary>
    public const string RegistryItemId = "RegistryItemId";
    /// <summary>"true" or "false".</summary>
    public const string HasSubjectItem = "HasSubjectItem";
}

/// <summary>External systems processes call ("rest" steps), managed in the back office.</summary>
public interface IRestConnectorRepository
{
    Task<Dsp.Workflow.Domain.Connectors.RestConnector?> GetAsync(string code, CancellationToken cancellationToken);
    Task<IReadOnlyList<Dsp.Workflow.Domain.Connectors.RestConnector>> ListAsync(CancellationToken cancellationToken);
    void Add(Dsp.Workflow.Domain.Connectors.RestConnector connector);
}

/// <summary>
/// The answer of an external call. <paramref name="Status"/> is 0 when no answer came (unreachable, timed out);
/// <paramref name="Body"/> is the JSON answer (or a JSON string for a non-JSON answer).
/// </summary>
public sealed record RestCallResult(int Status, string? Body, string? Error)
{
    public bool IsSuccess => Status is >= 200 and < 300;

    /// <summary>The system's Retry-After (429 / 503), when it sent one.</summary>
    public TimeSpan? RetryAfter { get; init; }
}

/// <summary>When an external call is worth repeating, and how long to wait first.</summary>
public static class RestRetry
{
    private static readonly TimeSpan MaxBackoff = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan MaxRetryAfter = TimeSpan.FromSeconds(60);

    /// <summary>No answer (unreachable, timed out), or an answer that says "try again later". Never 4xx errors that would repeat.</summary>
    public static bool IsTransient(RestCallResult result) => result.Status is 0 or 408 or 429 or 502 or 503 or 504;

    /// <summary>2, 4, 8, 16, 30 seconds after attempts 1..5; the system's Retry-After when given (at most 60 seconds).</summary>
    public static TimeSpan Delay(int attempt, TimeSpan? retryAfter)
    {
        if (retryAfter is { } asked && asked > TimeSpan.Zero)
        {
            return asked < MaxRetryAfter ? asked : MaxRetryAfter;
        }

        var backoff = TimeSpan.FromSeconds(Math.Pow(2, Math.Clamp(attempt, 1, 10)));
        return backoff < MaxBackoff ? backoff : MaxBackoff;
    }
}

public interface IRestCaller
{
    Task<RestCallResult> CallAsync(Dsp.Workflow.Domain.Connectors.RestConnector connector, RestMethod method, string path, string? body, CancellationToken cancellationToken);
}

/// <summary>Answers of external call steps per application, for later conditions (latest answer per step).</summary>
public interface IStepResultStore
{
    Task<string?> GetAsync(Guid applicationId, string stepId, CancellationToken cancellationToken);

    /// <summary>Stages the answer; saved with the unit of work.</summary>
    Task SetAsync(Guid applicationId, string stepId, string json, DateTimeOffset now, CancellationToken cancellationToken);
}
