using Dsp.Platform.Domain.Localization;
using Dsp.Workflow.Application.Abstractions;
using Dsp.Workflow.Domain.Processes;
using Dsp.Workflow.Domain.Tasks;
using Microsoft.Extensions.DependencyInjection;

namespace Dsp.Workflow.Engine.Tests;

/// <summary>Assignment rules of task steps on a real Elsa runtime.</summary>
public sealed class AssignmentTests : IAsyncLifetime
{
    private ElsaHost _host = null!;

    public async Task InitializeAsync() => _host = await ElsaHost.StartAsync();

    public async Task DisposeAsync() => await _host.DisposeAsync();

    private static LocalizedText L(string en) => LocalizedText.Of(("en", en), ("ar", en));

    private static TaskStep Task(string id, string queue, string next, TaskAssignment? assignment = null, string outcome = "Done") => new()
    {
        Id = id,
        Title = L(id),
        Queue = queue,
        Assignment = assignment,
        Outcomes = [new TaskStepOutcome { Code = outcome, Label = L(outcome), Next = next }],
    };

    private async Task StartAsync(ProcessDefinition process, Guid app)
    {
        var deployment = await _host.UseAsync(sp => sp.GetRequiredService<IProcessDeployer>().DeployAsync(process, CancellationToken.None));
        await _host.UseAsync(sp => sp.GetRequiredService<IWorkflowEngine>().StartApplicationWorkflowAsync(deployment.DefinitionId, app, new Dictionary<string, object>
        {
            [WorkflowInputKeys.ApplicationId] = app.ToString(),
            [WorkflowInputKeys.ReferenceNumber] = "DSP-2026-000100",
            [WorkflowInputKeys.ServiceName] = L("Service").ToJson(),
            [WorkflowInputKeys.ApplicantUserId] = "citizen-1",
            [WorkflowInputKeys.ApplicantName] = L("Sara").ToJson(),
        }, CancellationToken.None));
    }

    private HumanTask Open(Guid app, string step) =>
        _host.Tasks.All.Single(t => t.ApplicationId == app && t.StepId == step && t.Status is HumanTaskStatus.Open or HumanTaskStatus.Claimed);

    private async Task CompleteAsync(HumanTask task, string officer)
    {
        if (task.Status == HumanTaskStatus.Open)
        {
            Assert.True(task.Claim(officer, L(officer)).IsSuccess);
        }

        Assert.True(task.Complete(task.AssigneeId!, "Done", null, DateTimeOffset.UtcNow).IsSuccess);
        await _host.UseAsync(sp => sp.GetRequiredService<IWorkflowEngine>().ResumeHumanTaskAsync(task.Id, CancellationToken.None));
    }

    [Fact]
    public async Task The_same_officer_and_the_team_leader_are_assigned_by_rule()
    {
        _host.Queues.Add(QueueSettings.Create("officer", [new QueueLeader("lead-a", L("Lead A")), new QueueLeader("lead-b", L("Lead B"))], "admin", DateTimeOffset.UtcNow).Value);
        var process = new ProcessDefinition
        {
            Id = "assignment",
            Name = L("Assignment"),
            Start = "review",
            Steps =
            [
                Task("review", "officer", "recheck"),
                Task("recheck", "officer", "approve", new TaskAssignment { Rule = AssignmentRule.SameOfficerAs, Step = "review" }),
                Task("approve", "managers", "done", new TaskAssignment { Rule = AssignmentRule.LeaderOf, Step = "review" }),
                new StatusStep { Id = "done", Status = "Approved" },
            ],
        };
        var app = Guid.NewGuid();
        await StartAsync(process, app);

        await ElsaHost.EventuallyAsync(() => _host.Tasks.All.Any(t => t.StepId == "review" && t.ApplicationId == app), "review task");
        var review = Open(app, "review");
        Assert.Equal(HumanTaskStatus.Open, review.Status); // plain queue task
        await CompleteAsync(review, "officer-7");

        await ElsaHost.EventuallyAsync(() => _host.Tasks.All.Any(t => t.StepId == "recheck" && t.ApplicationId == app), "recheck task");
        var recheck = Open(app, "recheck");
        Assert.Equal((HumanTaskStatus.Claimed, "officer-7"), (recheck.Status, recheck.AssigneeId));
        Assert.Contains(recheck.History, e => e.Action == TaskActions.Assigned && e.Note!.Contains("same officer as step review"));
        Assert.Equal([TaskActions.Created, TaskActions.Assigned], recheck.History.OrderBy(e => e.Sequence).Select(e => e.Action));

        // lead-a already has work, so the least busy leader (lead-b) gets the approval.
        var busy = HumanTask.Create(Guid.NewGuid(), Guid.NewGuid(), "X", L("S"), L("T"), null, "officer", [new TaskOutcome("Done", L("Done"), false)], "wf", DateTimeOffset.UtcNow, null).Value;
        busy.Assign("lead-a", L("Lead A"));
        _host.Tasks.Add(busy);
        await CompleteAsync(recheck, "officer-7");

        await ElsaHost.EventuallyAsync(() => _host.Tasks.All.Any(t => t.StepId == "approve" && t.ApplicationId == app), "approval task");
        var approval = Open(app, "approve");
        Assert.Equal(("managers", "lead-b"), (approval.Queue, approval.AssigneeId));
    }

    [Fact]
    public async Task Rules_that_find_nobody_leave_the_task_in_its_queue()
    {
        var process = new ProcessDefinition
        {
            Id = "assignment-fallback",
            Name = L("Fallback"),
            Start = "approve",
            Steps =
            [
                Task("approve", "managers", "done", new TaskAssignment { Rule = AssignmentRule.SameOfficerAs, Step = "approve" }),
                new StatusStep { Id = "done", Status = "Approved" },
            ],
        };
        var app = Guid.NewGuid();
        await StartAsync(process, app);

        await ElsaHost.EventuallyAsync(() => _host.Tasks.All.Any(t => t.ApplicationId == app), "task");
        var task = Open(app, "approve");
        Assert.Equal(HumanTaskStatus.Open, task.Status);
        Assert.Contains(task.History, e => e.Action == TaskActions.AssignmentSkipped);
    }
}
