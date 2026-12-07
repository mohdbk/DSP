using Dsp.Contracts.Workflow;
using Dsp.Platform.Domain.Localization;
using Dsp.Workflow.Application.Abstractions;
using Dsp.Workflow.Domain.Processes;
using Dsp.Workflow.Domain.Tasks;
using Dsp.Workflow.Domain.Timers;
using Elsa.Workflows;
using Microsoft.Extensions.DependencyInjection;

namespace Dsp.Workflow.Engine.Tests;

/// <summary>Wait steps, time-outs (payment, resubmission, task) and task SLAs on a real Elsa runtime.</summary>
public sealed class TimerTests : IAsyncLifetime
{
    private ElsaHost _host = null!;

    public async Task InitializeAsync() => _host = await ElsaHost.StartAsync();

    public async Task DisposeAsync() => await _host.DisposeAsync();

    private static LocalizedText L(string en) => LocalizedText.Of(("en", en), ("ar", en));

    private async Task StartAsync(ProcessDefinition process, Guid app, decimal fee = 0)
    {
        await _host.ApplicationData.SetAsync(app, "{}", DateTimeOffset.UtcNow, CancellationToken.None);
        var deployment = await _host.UseAsync(sp => sp.GetRequiredService<IProcessDeployer>().DeployAsync(process, CancellationToken.None));
        await _host.UseAsync(sp => sp.GetRequiredService<IWorkflowEngine>().StartApplicationWorkflowAsync(deployment.DefinitionId, app, new Dictionary<string, object>
        {
            [WorkflowInputKeys.ApplicationId] = app.ToString(),
            [WorkflowInputKeys.ReferenceNumber] = "DSP-2026-000099",
            [WorkflowInputKeys.ServiceCode] = "SVC",
            [WorkflowInputKeys.ServiceName] = L("Service").ToJson(),
            [WorkflowInputKeys.Fee] = fee.ToString(System.Globalization.CultureInfo.InvariantCulture),
            [WorkflowInputKeys.Currency] = "AED",
            [WorkflowInputKeys.ApplicantUserId] = "citizen-1",
            [WorkflowInputKeys.ApplicantName] = L("Sara").ToJson(),
            [WorkflowInputKeys.ApplicantEmail] = string.Empty,
        }, CancellationToken.None));
    }

    private IReadOnlyList<string> Statuses(Guid app) =>
        [.. _host.Bus.Of<SetApplicationStatus>().Where(s => s.ApplicationId == app).Select(s => s.Status)];

    private WorkflowTimer PendingTimer(Guid app) => _host.Timers.All.Single(t => t.ApplicationId == app && t.IsPending);

    /// <summary>What the clock does when the timer is due (without waiting for it).</summary>
    private async Task FireAsync(WorkflowTimer timer)
    {
        Assert.True(timer.Fire(DateTimeOffset.UtcNow));
        await _host.UseAsync(sp => sp.GetRequiredService<IWorkflowEngine>().FireTimerAsync(timer.Id, CancellationToken.None));
    }

    private static TaskStep Review(string next, ProcessDuration? timeout = null, TaskSla? sla = null) => new()
    {
        Id = "review",
        Title = L("Review"),
        Queue = "officer",
        Sla = sla,
        Timeout = timeout,
        OnTimeout = timeout is null ? null : "expired",
        Outcomes = [new TaskStepOutcome { Code = "Approve", Label = L("Approve"), Next = next }],
    };

    [Fact]
    public async Task Unpaid_applications_are_cancelled_when_the_payment_times_out()
    {
        var process = new ProcessDefinition
        {
            Id = "pay-or-cancel",
            Name = L("Pay"),
            Start = "pay",
            Steps =
            [
                new PaymentStep { Id = "pay", Timeout = new ProcessDuration(7, DurationUnit.Days), OnTimeout = "cancel", Next = "approve" },
                new StatusStep { Id = "cancel", Status = "Cancelled" },
                new StatusStep { Id = "approve", Status = "Approved" },
            ],
        };
        var app = Guid.NewGuid();

        await StartAsync(process, app, fee: 100);

        await ElsaHost.EventuallyAsync(() => _host.Timers.All.Any(t => t.ApplicationId == app), "time-out scheduled");
        var timer = PendingTimer(app);
        Assert.Equal(TimerKind.Timeout, timer.Kind);
        Assert.InRange(timer.DueAt, DateTimeOffset.UtcNow.AddDays(7).AddMinutes(-1), DateTimeOffset.UtcNow.AddDays(7).AddMinutes(1));

        await FireAsync(timer);
        await ElsaHost.EventuallyAsync(() => Statuses(app).Contains("Cancelled"), "cancelled");
        await ElsaHost.EventuallyAsync(() => _host.InstanceStatusAsync(app).Result == WorkflowStatus.Finished, "finished");
        Assert.DoesNotContain("Approved", Statuses(app));
    }

    [Fact]
    public async Task Paying_in_time_cancels_the_timer_and_continues()
    {
        var process = new ProcessDefinition
        {
            Id = "pay-in-time",
            Name = L("Pay"),
            Start = "pay",
            Steps =
            [
                new PaymentStep { Id = "pay", Timeout = new ProcessDuration(3, DurationUnit.WorkingDays), OnTimeout = "cancel", Next = "approve" },
                new StatusStep { Id = "cancel", Status = "Cancelled" },
                new StatusStep { Id = "approve", Status = "Approved" },
            ],
        };
        var app = Guid.NewGuid();

        await StartAsync(process, app, fee: 100);
        await ElsaHost.EventuallyAsync(() => _host.Timers.All.Any(t => t.ApplicationId == app), "time-out scheduled");
        await _host.UseAsync(sp => sp.GetRequiredService<IWorkflowEngine>().SignalPaymentCompletedAsync(app, CancellationToken.None));

        await ElsaHost.EventuallyAsync(() => Statuses(app).Contains("Approved"), "approved");
        Assert.NotNull(_host.Timers.All.Single(t => t.ApplicationId == app).CancelledAt);
        Assert.DoesNotContain("Cancelled", Statuses(app));
    }

    [Fact]
    public async Task Undecided_tasks_time_out_and_take_the_timed_out_path()
    {
        var process = new ProcessDefinition
        {
            Id = "task-timeout",
            Name = L("Timeout"),
            Start = "review",
            Steps = [Review("approve", new ProcessDuration(5, DurationUnit.WorkingDays)), new StatusStep { Id = "expired", Status = "Rejected" }, new StatusStep { Id = "approve", Status = "Approved" }],
        };
        var app = Guid.NewGuid();

        await StartAsync(process, app);
        await ElsaHost.EventuallyAsync(() => _host.Timers.All.Any(t => t.ApplicationId == app), "time-out scheduled");

        await FireAsync(PendingTimer(app));
        await ElsaHost.EventuallyAsync(() => Statuses(app).Contains("Rejected"), "timed-out path");
        var task = _host.Tasks.All.Single(t => t.ApplicationId == app);
        Assert.Equal((HumanTaskStatus.Cancelled, "TimedOut"), (task.Status, task.Outcome));
    }

    [Fact]
    public async Task Wait_steps_continue_when_their_timer_fires()
    {
        var process = new ProcessDefinition
        {
            Id = "cooling-off",
            Name = L("Wait"),
            Start = "wait",
            Steps = [new WaitStep { Id = "wait", Duration = new ProcessDuration(2, DurationUnit.WorkingDays), Next = "approve" }, new StatusStep { Id = "approve", Status = "Approved" }],
        };
        var app = Guid.NewGuid();

        await StartAsync(process, app);
        await ElsaHost.EventuallyAsync(() => _host.Timers.All.Any(t => t.ApplicationId == app), "wait scheduled");
        var timer = PendingTimer(app);
        Assert.Equal(TimerKind.Wait, timer.Kind);
        Assert.Equal(_host.Calendar.Add(timer.CreatedAt, new ProcessDuration(2, DurationUnit.WorkingDays)), timer.DueAt, TimeSpan.FromSeconds(5));
        Assert.Empty(Statuses(app));

        await FireAsync(timer);
        await ElsaHost.EventuallyAsync(() => Statuses(app).Contains("Approved"), "continued after the wait");
    }

    [Fact]
    public async Task Task_slas_follow_the_working_calendar_and_escalate_when_overdue()
    {
        var process = new ProcessDefinition
        {
            Id = "sla",
            Name = L("SLA"),
            Start = "review",
            Steps =
            [
                Review("approve", sla: new TaskSla { Due = new ProcessDuration(3, DurationUnit.WorkingDays), WarnBefore = new ProcessDuration(4, DurationUnit.WorkingHours), EscalateTo = "supervisor" }),
                new StatusStep { Id = "approve", Status = "Approved" },
            ],
        };
        var app = Guid.NewGuid();

        await StartAsync(process, app);
        await ElsaHost.EventuallyAsync(() => _host.Tasks.All.Any(t => t.ApplicationId == app), "task created");
        var task = _host.Tasks.All.Single(t => t.ApplicationId == app);
        var expectedDue = _host.Calendar.Add(task.CreatedAt, new ProcessDuration(3, DurationUnit.WorkingDays));
        Assert.Equal(expectedDue, task.DueAt!.Value, TimeSpan.FromSeconds(5));
        Assert.Equal(_host.Calendar.Subtract(task.DueAt!.Value, new ProcessDuration(4, DurationUnit.WorkingHours)), task.WarnAt!.Value, TimeSpan.FromSeconds(1));
        Assert.Equal("supervisor", task.EscalateTo);

        task.Claim("officer-1", L("Officer"));
        Assert.True(task.ApplySla(task.DueAt!.Value.AddMinutes(1)));
        Assert.Equal(("supervisor", "officer", HumanTaskStatus.Open), (task.Queue, task.EscalatedFrom, task.Status));
        Assert.Null(task.AssigneeId);
        Assert.Equal(SlaState.Overdue, task.SlaStateAt(task.DueAt!.Value.AddMinutes(1)));
        Assert.False(task.ApplySla(task.DueAt!.Value.AddHours(1))); // once
    }
}
