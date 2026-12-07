using Dsp.Workflow.Domain.Calendar;
using Dsp.Workflow.Domain.Timers;
using System.Collections.Concurrent;
using Dsp.Platform.Application.Abstractions;
using Dsp.Platform.Domain.Localization;
using Dsp.Workflow.Application;
using Dsp.Workflow.Application.Abstractions;
using Dsp.Workflow.Domain.Processes;
using Dsp.Workflow.Domain.Tasks;
using Dsp.Workflow.Infrastructure.Engine;
using Dsp.Workflow.Infrastructure.Engine.Processes;
using Elsa.Extensions;
using Elsa.Workflows.Management;
using Elsa.Workflows.Management.Filters;
using Elsa.Workflows;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Dsp.Workflow.Engine.Tests;

/// <summary>
/// A real Elsa 3 runtime (in-memory stores) with the DSP activities, the real deployer and engine adapter, and the real
/// "create human task" use case. Only the outbox (<see cref="RecordingEventBus"/>) and the task table are in memory.
/// </summary>
internal sealed class ElsaHost : IAsyncDisposable
{
    private readonly IHost _host;

    private ElsaHost(IHost host) => _host = host;

    public RecordingEventBus Bus => _host.Services.GetRequiredService<RecordingEventBus>();

    public InMemoryHumanTasks Tasks => _host.Services.GetRequiredService<InMemoryHumanTasks>();

    public InMemoryProcesses Processes => _host.Services.GetRequiredService<InMemoryProcesses>();

    public InMemoryApplicationData ApplicationData => _host.Services.GetRequiredService<InMemoryApplicationData>();

    public InMemoryTimers Timers => _host.Services.GetRequiredService<InMemoryTimers>();

    public InMemoryQueueSettings Queues => _host.Services.GetRequiredService<InMemoryQueueSettings>();

    public FakeExternalSystem External => _host.Services.GetRequiredService<FakeExternalSystem>();

    public WorkingCalendar Calendar => _host.Services.GetRequiredService<InMemoryCalendar>().Calendar;

    public static async Task<ElsaHost> StartAsync()
    {
        var builder = Host.CreateApplicationBuilder();
        builder.Services.AddElsa(elsa =>
        {
            elsa.UseJavaScript();
            elsa.AddActivitiesFrom<Dsp.Workflow.Infrastructure.Engine.Activities.CollectPayment>();
        });

        builder.Services.AddWorkflowApplication();
        builder.Services.AddSingleton(new LanguageSettings().Normalize());
        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddSingleton<RecordingEventBus>();
        builder.Services.AddSingleton<IEventBus>(sp => sp.GetRequiredService<RecordingEventBus>());
        builder.Services.AddSingleton<IUnitOfWork, NoOpUnitOfWork>();
        builder.Services.AddSingleton<InMemoryHumanTasks>();
        builder.Services.AddSingleton<IHumanTaskRepository>(sp => sp.GetRequiredService<InMemoryHumanTasks>());
        builder.Services.AddSingleton<InMemoryProcesses>();
        builder.Services.AddSingleton<IProcessRepository>(sp => sp.GetRequiredService<InMemoryProcesses>());
        builder.Services.AddSingleton<ICurrentUser, AnalystUser>();
        builder.Services.AddSingleton<Dsp.Platform.Application.Lists.IListExecutor, Dsp.Platform.Infrastructure.Lists.ListExecutor>();
        builder.Services.AddSingleton<FakeExternalSystem>();
        builder.Services.AddSingleton<IRestCaller>(sp => sp.GetRequiredService<FakeExternalSystem>());
        builder.Services.AddSingleton<IRestConnectorRepository>(sp => sp.GetRequiredService<FakeExternalSystem>());
        builder.Services.AddSingleton<IStepResultStore>(sp => sp.GetRequiredService<FakeExternalSystem>());
        builder.Services.AddSingleton<InMemoryQueueSettings>();
        builder.Services.AddSingleton<IQueueSettingsRepository>(sp => sp.GetRequiredService<InMemoryQueueSettings>());
        builder.Services.AddSingleton<InMemoryCalendar>();
        builder.Services.AddSingleton<IWorkingCalendarRepository>(sp => sp.GetRequiredService<InMemoryCalendar>());
        builder.Services.AddSingleton<InMemoryTimers>();
        builder.Services.AddSingleton<IWorkflowTimerRepository>(sp => sp.GetRequiredService<InMemoryTimers>());
        builder.Services.AddSingleton<InMemoryApplicationData>();
        builder.Services.AddSingleton<IApplicationDataStore>(sp => sp.GetRequiredService<InMemoryApplicationData>());
        builder.Services.AddScoped<IWorkflowEngine, ElsaWorkflowEngine>();
        builder.Services.AddScoped<IProcessDeployer, ElsaProcessDeployer>();

        var host = builder.Build();
        await host.StartAsync();
        return new ElsaHost(host);
    }

    public async Task<T> UseAsync<T>(Func<IServiceProvider, Task<T>> action)
    {
        await using var scope = _host.Services.CreateAsyncScope();
        return await action(scope.ServiceProvider);
    }

    public Task UseAsync(Func<IServiceProvider, Task> action) => UseAsync<object?>(async sp =>
    {
        await action(sp);
        return null;
    });

    public Task<WorkflowStatus?> InstanceStatusAsync(Guid applicationId) => UseAsync(async sp =>
    {
        var instance = await sp.GetRequiredService<IWorkflowInstanceStore>()
            .FindAsync(new WorkflowInstanceFilter { CorrelationId = applicationId.ToString() });
        return instance?.Status;
    });

    public Task<WorkflowSubStatus?> InstanceSubStatusAsync(Guid applicationId) => UseAsync(async sp =>
    {
        var instance = await sp.GetRequiredService<IWorkflowInstanceStore>()
            .FindAsync(new WorkflowInstanceFilter { CorrelationId = applicationId.ToString() });
        return instance?.SubStatus;
    });

    /// <summary>Waits until <paramref name="condition"/> holds; Elsa may resume on a background worker.</summary>
    public static async Task EventuallyAsync(Func<bool> condition, string because)
    {
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (!condition())
        {
            if (DateTime.UtcNow > deadline)
            {
                Assert.Fail($"Timed out waiting: {because}");
            }

            await Task.Delay(25);
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _host.StopAsync();
        _host.Dispose();
    }
}

internal sealed class RecordingEventBus : IEventBus
{
    public ConcurrentQueue<object> Published { get; } = new();

    public Task PublishAsync<T>(T integrationEvent, CancellationToken cancellationToken = default)
        where T : class
    {
        Published.Enqueue(integrationEvent);
        return Task.CompletedTask;
    }

    public IReadOnlyList<T> Of<T>() => [.. Published.OfType<T>()];
}

internal sealed class NoOpUnitOfWork : IUnitOfWork
{
    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) => Task.FromResult(0);
}

internal sealed class InMemoryHumanTasks : IHumanTaskRepository
{
    private readonly ConcurrentDictionary<Guid, HumanTask> _tasks = new();

    public IReadOnlyList<HumanTask> All => [.. _tasks.Values];

    public Task<HumanTask?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        Task.FromResult(_tasks.GetValueOrDefault(id));

    public Task<(IReadOnlyList<HumanTask> Items, int TotalCount)> SearchAsync(HumanTaskSearchCriteria criteria, CancellationToken cancellationToken) =>
        Task.FromResult<(IReadOnlyList<HumanTask>, int)>((All, All.Count));

    public Task<IReadOnlyList<HumanTask>> ListActiveByApplicationAsync(Guid applicationId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<HumanTask>>([.. _tasks.Values.Where(t => t.ApplicationId == applicationId && t.Status is not (HumanTaskStatus.Completed or HumanTaskStatus.Cancelled))]);

    public Task<IReadOnlyList<HumanTask>> ListSlaDueAsync(DateTimeOffset now, int take, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<HumanTask>>([.. _tasks.Values.Where(t => t.IsActive && t.DueAt != null
            && ((t.WarnAt <= now && t.WarnedAt == null) || (t.DueAt <= now && t.EscalatedAt == null)))]);

    public Task<HumanTask?> FindLatestForStepAsync(Guid applicationId, string stepId, bool completedOnly, CancellationToken cancellationToken) =>
        Task.FromResult(_tasks.Values.Where(t => t.ApplicationId == applicationId && t.StepId == stepId && (!completedOnly || t.Status == HumanTaskStatus.Completed))
            .OrderByDescending(t => t.CreatedAt).FirstOrDefault());

    public Task<int> CountActiveAssignedAsync(string userId, CancellationToken cancellationToken) =>
        Task.FromResult(_tasks.Values.Count(t => t.AssigneeId == userId && t.Status == HumanTaskStatus.Claimed));

    public Task<IReadOnlyList<HumanTask>> GetManyAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<HumanTask>>([.. _tasks.Values.Where(t => ids.Contains(t.Id))]);

    public Task<IReadOnlyList<string>> ListQueuesAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<string>>([.. _tasks.Values.Select(t => t.Queue).Distinct()]);

    public IQueryable<HumanTask> Query() => _tasks.Values.ToList().AsQueryable();

    public Task<IReadOnlyDictionary<string, QueueWorkload>> WorkloadByQueueAsync(DateTimeOffset now, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyDictionary<string, QueueWorkload>>(_tasks.Values
            .Where(t => t.Status is HumanTaskStatus.Open or HumanTaskStatus.Claimed)
            .GroupBy(t => t.Queue)
            .ToDictionary(g => g.Key, g => new QueueWorkload(g.Count(), g.Count(t => t.AssigneeId == null), g.Count(t => t.DueAt <= now))));

    public void Add(HumanTask task) => _tasks[task.Id] = task;
}

/// <summary>Connectors, a scripted external system (answers by path) and the saved answers.</summary>
public sealed class FakeExternalSystem : IRestCaller, IRestConnectorRepository, IStepResultStore
{
    private readonly ConcurrentDictionary<string, Dsp.Workflow.Domain.Connectors.RestConnector> _connectors = new();
    private readonly ConcurrentDictionary<(Guid, string), string> _results = new();

    public ConcurrentDictionary<string, RestCallResult> Answers { get; } = new();

    /// <summary>Answers given one per call, before <see cref="Answers"/> (e.g. 503, 503, then 200).</summary>
    public ConcurrentDictionary<string, ConcurrentQueue<RestCallResult>> Sequences { get; } = new();

    public ConcurrentQueue<(RestMethod Method, string Path, string? Body)> Calls { get; } = new();

    public Task<RestCallResult> CallAsync(Dsp.Workflow.Domain.Connectors.RestConnector connector, RestMethod method, string path, string? body, CancellationToken cancellationToken)
    {
        Calls.Enqueue((method, path, body));
        if (Sequences.TryGetValue(path, out var sequence) && sequence.TryDequeue(out var next))
        {
            return Task.FromResult(next);
        }

        return Task.FromResult(Answers.TryGetValue(path, out var answer) ? answer : new RestCallResult(0, null, "unreachable"));
    }

    public Task<Dsp.Workflow.Domain.Connectors.RestConnector?> GetAsync(string code, CancellationToken cancellationToken) => Task.FromResult(_connectors.GetValueOrDefault(code));

    public Task<IReadOnlyList<Dsp.Workflow.Domain.Connectors.RestConnector>> ListAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<Dsp.Workflow.Domain.Connectors.RestConnector>>([.. _connectors.Values]);

    public void Add(Dsp.Workflow.Domain.Connectors.RestConnector connector) => _connectors[connector.Id] = connector;

    public Task<string?> GetAsync(Guid applicationId, string stepId, CancellationToken cancellationToken) => Task.FromResult(_results.GetValueOrDefault((applicationId, stepId)));

    public Task SetAsync(Guid applicationId, string stepId, string json, DateTimeOffset now, CancellationToken cancellationToken)
    {
        _results[(applicationId, stepId)] = json;
        return Task.CompletedTask;
    }
}

internal sealed class InMemoryQueueSettings : IQueueSettingsRepository
{
    private readonly ConcurrentDictionary<string, QueueSettings> _queues = new();

    public Task<QueueSettings?> GetAsync(string queue, CancellationToken cancellationToken) => Task.FromResult(_queues.GetValueOrDefault(queue));

    public Task<IReadOnlyList<QueueSettings>> ListAsync(CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<QueueSettings>>([.. _queues.Values]);

    public void Add(QueueSettings settings) => _queues[settings.Id] = settings;
}

internal sealed class InMemoryCalendar : IWorkingCalendarRepository
{
    public WorkingCalendar Calendar { get; } = WorkingCalendar.CreateDefault(DateTimeOffset.UtcNow);

    public Task<WorkingCalendar> GetOrCreateAsync(CancellationToken cancellationToken) => Task.FromResult(Calendar);
}

internal sealed class InMemoryTimers : IWorkflowTimerRepository
{
    private readonly ConcurrentDictionary<Guid, WorkflowTimer> _timers = new();

    public IReadOnlyList<WorkflowTimer> All => [.. _timers.Values];

    public Task<WorkflowTimer?> GetAsync(Guid id, CancellationToken cancellationToken) => Task.FromResult(_timers.GetValueOrDefault(id));

    public Task<IReadOnlyList<WorkflowTimer>> ListDueAsync(DateTimeOffset now, int take, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<WorkflowTimer>>([.. _timers.Values.Where(t => t.IsPending && t.DueAt <= now)]);

    public Task<bool> TryFireAsync(Guid id, DateTimeOffset now, CancellationToken cancellationToken) =>
        Task.FromResult(_timers.TryGetValue(id, out var t) && t.Fire(now));

    public void Add(WorkflowTimer timer) => _timers[timer.Id] = timer;
}

internal sealed class InMemoryProcesses : IProcessRepository
{
    private readonly ConcurrentDictionary<string, WorkflowProcess> _processes = new();

    public IReadOnlyList<WorkflowProcess> All => [.. _processes.Values];

    public Task<WorkflowProcess?> GetAsync(string id, CancellationToken cancellationToken) => Task.FromResult(_processes.GetValueOrDefault(id));

    public Task<IReadOnlyList<WorkflowProcess>> ListAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<WorkflowProcess>>([.. _processes.Values]);

    public Task<bool> ExistsAsync(string id, CancellationToken cancellationToken) => Task.FromResult(_processes.ContainsKey(id));

    public void Add(WorkflowProcess process) => _processes[process.Id] = process;
}

internal sealed class AnalystUser : ICurrentUser
{
    public bool IsAuthenticated => true;
    public UserKind Kind => UserKind.Staff;
    public string UserId => "analyst-1";
    public string? EmiratesId => null;
    public string? Email => null;
    public LocalizedText Name => LocalizedText.Of(("en", "Analyst"));
    public IReadOnlyList<string> Groups => [];
}

internal sealed class InMemoryApplicationData : IApplicationDataStore
{
    private readonly ConcurrentDictionary<Guid, string> _data = new();

    public Task<string?> GetAsync(Guid applicationId, CancellationToken cancellationToken) =>
        Task.FromResult(_data.TryGetValue(applicationId, out var d) ? d : null);

    public Task SetAsync(Guid applicationId, string data, DateTimeOffset now, CancellationToken cancellationToken)
    {
        _data[applicationId] = data;
        return Task.CompletedTask;
    }
}
