using Dsp.Platform.Domain.Localization;
using Dsp.Workflow.Application.Abstractions;
using Dsp.Workflow.Domain.Processes;
using Dsp.Workflow.Domain.Tasks;
using Elsa.Workflows;
using Microsoft.Extensions.DependencyInjection;
using SetApplicationStatusMessage = Dsp.Contracts.Workflow.SetApplicationStatus;
using SendNotificationMessage = Dsp.Contracts.Notifications.SendNotification;

namespace Dsp.Workflow.Engine.Tests;

/// <summary>Parallel branches and every join rule on a real Elsa runtime, including cancellation of branches no longer needed.</summary>
public sealed class ParallelExecutionTests : IAsyncLifetime
{
    private ElsaHost _host = null!;

    public async Task InitializeAsync() => _host = await ElsaHost.StartAsync();

    public async Task DisposeAsync() => await _host.DisposeAsync();

    private static LocalizedText L(string en) => LocalizedText.Of(("en", en), ("ar", en));

    private static readonly string[] Departments = ["legal", "finance", "security"];

    private static TaskStep Review(string id, string queue, string? next) => new()
    {
        Id = id,
        Title = L($"Review ({queue})"),
        Queue = queue,
        Outcomes =
        [
            new TaskStepOutcome { Code = "Approve", Label = L("Approve"), Next = next },
            new TaskStepOutcome { Code = "Reject", Label = L("Reject"), RequiresNote = true, Next = next },
        ],
    };

    /// <summary>under-review → parallel (legal | finance | security reviews) → join → approved / rejected.</summary>
    private static ProcessDefinition Process(string id, JoinStep join, bool notifyInLegal = false)
    {
        var steps = new List<ProcessStep>
        {
            new StatusStep { Id = "under-review", Status = "UnderReview", Next = "reviews" },
            new ParallelStep
            {
                Id = "reviews",
                Join = "decide",
                Branches = [.. Departments.Select(d => new ParallelBranch { Id = d, Label = L(d), Next = d == "legal" && notifyInLegal ? "legal-notice" : $"{d}-review" })],
            },
            join with { Id = "decide" },
            new StatusStep { Id = "approved", Status = "Approved" },
        };
        if (join.Mode == JoinMode.Vote)
        {
            steps.Add(new StatusStep { Id = "rejected", Status = "Rejected", IncludeTaskNote = true });
        }
        steps.AddRange(Departments.Select(d => Review($"{d}-review", d, "decide")));
        if (notifyInLegal)
        {
            steps.Add(new NotificationStep { Id = "legal-notice", Title = L("Legal review started"), Body = L("Body"), Next = "legal-review" });
        }

        return new ProcessDefinition { Id = id, Name = L(id), Start = "under-review", Steps = steps };
    }

    private async Task<Guid> RunAsync(ProcessDefinition process)
    {
        var validation = ProcessValidator.Validate(process, ["ar", "en"]);
        Assert.True(validation.IsValid, string.Join("\n", validation.Issues));

        var deployment = await _host.UseAsync(sp => sp.GetRequiredService<IProcessDeployer>().DeployAsync(process, CancellationToken.None));
        var app = Guid.NewGuid();
        await _host.UseAsync(sp => sp.GetRequiredService<IWorkflowEngine>().StartApplicationWorkflowAsync(deployment.DefinitionId, app, new Dictionary<string, object>
        {
            [WorkflowInputKeys.ApplicationId] = app.ToString(),
            [WorkflowInputKeys.ReferenceNumber] = "DSP-2026-000500",
            [WorkflowInputKeys.ServiceName] = L("Svc").ToJson(),
            [WorkflowInputKeys.Fee] = "0",
            [WorkflowInputKeys.ApplicantUserId] = "citizen-1",
        }, CancellationToken.None));
        await ElsaHost.EventuallyAsync(() => Tasks(app).Count == 3, "three department tasks open at once");
        return app;
    }

    private List<HumanTask> Tasks(Guid app) => [.. _host.Tasks.All.Where(t => t.ApplicationId == app)];

    private HumanTask TaskFor(Guid app, string queue) => Tasks(app).Single(t => t.Queue == queue);

    private async Task DecideAsync(Guid app, string queue, string outcome, string? note = null)
    {
        var task = TaskFor(app, queue);
        Assert.True(task.Claim("officer-" + queue, L("Officer")).IsSuccess);
        Assert.True(task.Complete("officer-" + queue, outcome, note, DateTimeOffset.UtcNow).IsSuccess);
        await _host.UseAsync(sp => sp.GetRequiredService<IWorkflowEngine>().ResumeHumanTaskAsync(task.Id, CancellationToken.None));
    }

    private IReadOnlyList<SetApplicationStatusMessage> Statuses(Guid app) => [.. _host.Bus.Of<SetApplicationStatusMessage>().Where(s => s.ApplicationId == app)];

    private Task FinishedAsync(Guid app) =>
        ElsaHost.EventuallyAsync(() => _host.InstanceStatusAsync(app).Result == WorkflowStatus.Finished, "instance finished");

    [Fact]
    public async Task Vote_unanimous_approves_only_when_every_branch_approves()
    {
        var app = await RunAsync(Process("vote-all", new JoinStep { Id = "x", Mode = JoinMode.Vote, ApproveOutcomes = ["Approve"], Approved = "approved", Rejected = "rejected" }));
        Assert.All(Tasks(app), t => Assert.Equal(HumanTaskStatus.Open, t.Status));

        await DecideAsync(app, "legal", "Approve");
        await DecideAsync(app, "finance", "Approve");
        await Task.Delay(300);
        Assert.Equal(["UnderReview"], Statuses(app).Select(s => s.Status)); // still waiting for security

        await DecideAsync(app, "security", "Approve");
        await ElsaHost.EventuallyAsync(() => Statuses(app).Any(s => s.Status == "Approved"), "approved");
        await FinishedAsync(app);
    }

    [Fact]
    public async Task Vote_rejects_as_soon_as_approval_is_impossible_cancels_the_rest_and_carries_the_note()
    {
        var app = await RunAsync(Process("vote-reject", new JoinStep { Id = "x", Mode = JoinMode.Vote, ApproveOutcomes = ["Approve"], Approved = "approved", Rejected = "rejected" }));

        await DecideAsync(app, "legal", "Approve");
        await DecideAsync(app, "finance", "Reject", "Budget code missing.");

        await ElsaHost.EventuallyAsync(() => Statuses(app).Any(s => s.Status == "Rejected"), "rejected without waiting for security");
        Assert.Equal("Budget code missing.", Statuses(app).Single(s => s.Status == "Rejected").Note);
        await ElsaHost.EventuallyAsync(() => TaskFor(app, "security").Status == HumanTaskStatus.Cancelled, "security task cancelled in the inbox");
        await FinishedAsync(app);
    }

    [Fact]
    public async Task Vote_majority_two_of_three()
    {
        var app = await RunAsync(Process("vote-majority", new JoinStep { Id = "x", Mode = JoinMode.Vote, ApproveOutcomes = ["Approve"], Required = 2, Approved = "approved", Rejected = "rejected" }));

        await DecideAsync(app, "legal", "Reject", "No.");
        await DecideAsync(app, "security", "Approve");
        await Task.Delay(300);
        Assert.DoesNotContain(Statuses(app), s => s.Status is "Approved" or "Rejected"); // 1 of 2 approvals, still possible

        await DecideAsync(app, "finance", "Approve");
        await ElsaHost.EventuallyAsync(() => Statuses(app).Any(s => s.Status == "Approved"), "approved by majority");
    }

    [Fact]
    public async Task All_waits_for_every_branch_whatever_they_decide()
    {
        var app = await RunAsync(Process("join-all", new JoinStep { Id = "x", Mode = JoinMode.All, Next = "approved" }, notifyInLegal: true));
        Assert.Single(_host.Bus.Of<SendNotificationMessage>()); // the legal branch notified before its task

        await DecideAsync(app, "legal", "Reject", "x");
        await DecideAsync(app, "finance", "Approve");
        await Task.Delay(300);
        Assert.DoesNotContain(Statuses(app), s => s.Status == "Approved");

        await DecideAsync(app, "security", "Reject", "y");
        await ElsaHost.EventuallyAsync(() => Statuses(app).Any(s => s.Status == "Approved"), "continued after all three");
    }

    [Fact]
    public async Task Any_continues_with_the_first_branch_and_cancels_the_others()
    {
        var app = await RunAsync(Process("join-any", new JoinStep { Id = "x", Mode = JoinMode.Any, Next = "approved" }));

        await DecideAsync(app, "finance", "Approve");

        await ElsaHost.EventuallyAsync(() => Statuses(app).Any(s => s.Status == "Approved"), "continued after the first branch");
        await ElsaHost.EventuallyAsync(() => Tasks(app).Count(t => t.Status == HumanTaskStatus.Cancelled) == 2, "other two tasks cancelled");
        await FinishedAsync(app);
    }

    [Fact]
    public async Task Count_continues_after_n_branches()
    {
        var app = await RunAsync(Process("join-count", new JoinStep { Id = "x", Mode = JoinMode.Count, Count = 2, Next = "approved" }));

        await DecideAsync(app, "legal", "Approve");
        await Task.Delay(300);
        Assert.DoesNotContain(Statuses(app), s => s.Status == "Approved");

        await DecideAsync(app, "security", "Reject", "n");
        await ElsaHost.EventuallyAsync(() => Statuses(app).Any(s => s.Status == "Approved"), "continued after two branches");
        await ElsaHost.EventuallyAsync(() => TaskFor(app, "finance").Status == HumanTaskStatus.Cancelled, "third task cancelled");
    }

    [Fact]
    public async Task Nested_parallel_inside_a_branch_and_any_rule_skips_the_abandoned_nested_work()
    {
        // outer (any): technical branch = inner parallel (all) of two engineers; admin branch = one task.
        var process = new ProcessDefinition
        {
            Id = "nested",
            Name = L("Nested"),
            Start = "outer",
            Steps =
            [
                new ParallelStep
                {
                    Id = "outer", Join = "outer-join",
                    Branches = [new ParallelBranch { Id = "technical", Next = "inner" }, new ParallelBranch { Id = "admin", Next = "admin-review" }],
                },
                new ParallelStep
                {
                    Id = "inner", Join = "inner-join",
                    Branches = [new ParallelBranch { Id = "civil", Next = "civil-review" }, new ParallelBranch { Id = "electrical", Next = "electrical-review" }],
                },
                Review("civil-review", "civil", "inner-join"),
                Review("electrical-review", "electrical", "inner-join"),
                new JoinStep { Id = "inner-join", Mode = JoinMode.All, Next = "technical-sign-off" },
                Review("technical-sign-off", "chief", "outer-join"),
                Review("admin-review", "admin", "outer-join"),
                new JoinStep { Id = "outer-join", Mode = JoinMode.Any, Next = "approved" },
                new StatusStep { Id = "approved", Status = "Approved" },
            ],
        };
        var validation = ProcessValidator.Validate(process, ["ar", "en"]);
        Assert.True(validation.IsValid, string.Join("\n", validation.Issues));

        var deployment = await _host.UseAsync(sp => sp.GetRequiredService<IProcessDeployer>().DeployAsync(process, CancellationToken.None));
        var app = Guid.NewGuid();
        await _host.UseAsync(sp => sp.GetRequiredService<IWorkflowEngine>().StartApplicationWorkflowAsync(deployment.DefinitionId, app, new Dictionary<string, object>
        {
            [WorkflowInputKeys.ApplicationId] = app.ToString(),
            [WorkflowInputKeys.ReferenceNumber] = "DSP-2026-000501",
            [WorkflowInputKeys.ServiceName] = L("Svc").ToJson(),
            [WorkflowInputKeys.ApplicantUserId] = "citizen-1",
        }, CancellationToken.None));

        await ElsaHost.EventuallyAsync(() => Tasks(app).Count == 3, "civil, electrical and admin tasks open");
        await DecideAsync(app, "civil", "Approve");
        await DecideAsync(app, "admin", "Approve"); // outer 'any' is satisfied by the admin branch

        await ElsaHost.EventuallyAsync(() => Statuses(app).Any(s => s.Status == "Approved"), "approved via admin branch");
        await ElsaHost.EventuallyAsync(() => TaskFor(app, "electrical").Status == HumanTaskStatus.Cancelled, "nested electrical task cancelled");
        await FinishedAsync(app);
        Assert.DoesNotContain(Tasks(app), t => t.Queue == "chief"); // the abandoned branch never reached its sign-off task
    }
}
