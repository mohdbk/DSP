using Dsp.Platform.Domain.Localization;
using Dsp.Workflow.Application.Abstractions;
using Dsp.Workflow.Domain.Processes;
using Dsp.Workflow.Domain.Tasks;
using Elsa.Workflows;
using Microsoft.Extensions.DependencyInjection;
using SetApplicationStatusMessage = Dsp.Contracts.Workflow.SetApplicationStatus;
using RequestApplicationPayment = Dsp.Contracts.Workflow.RequestApplicationPayment;
using SendNotificationMessage = Dsp.Contracts.Notifications.SendNotification;

namespace Dsp.Workflow.Engine.Tests;

/// <summary>
/// Runs compiled DSP processes on a real Elsa runtime: deploy (compile → Elsa JSON → publish), start, then resume through the
/// same signals production uses (payment completed, task completed, resubmitted). Proves loops and branch merges behave.
/// </summary>
public sealed class ProcessExecutionTests : IAsyncLifetime
{
    private ElsaHost _host = null!;

    public async Task InitializeAsync() => _host = await ElsaHost.StartAsync();

    public async Task DisposeAsync() => await _host.DisposeAsync();

    private static ProcessDefinition Sample() =>
        ProcessJson.Deserialize(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Samples", "standard-approval.process.json")));

    private static LocalizedText L(string en, string ar) => LocalizedText.Of(("en", en), ("ar", ar));

    private Task<ProcessDeployment> DeployAsync(ProcessDefinition process) =>
        _host.UseAsync(sp => sp.GetRequiredService<IProcessDeployer>().DeployAsync(process, CancellationToken.None));

    private Task StartAsync(string definitionId, Guid applicationId, decimal fee) =>
        _host.UseAsync(sp => sp.GetRequiredService<IWorkflowEngine>().StartApplicationWorkflowAsync(definitionId, applicationId, new Dictionary<string, object>
        {
            [WorkflowInputKeys.ApplicationId] = applicationId.ToString(),
            [WorkflowInputKeys.ReferenceNumber] = "DSP-2026-000042",
            [WorkflowInputKeys.ServiceId] = Guid.NewGuid().ToString(),
            [WorkflowInputKeys.ServiceVersion] = "1",
            [WorkflowInputKeys.ServiceCode] = "EQV",
            [WorkflowInputKeys.ServiceName] = L("Equivalency", "معادلة").ToJson(),
            [WorkflowInputKeys.Fee] = fee.ToString(System.Globalization.CultureInfo.InvariantCulture),
            [WorkflowInputKeys.Currency] = "AED",
            [WorkflowInputKeys.ApplicantUserId] = "citizen-1",
            [WorkflowInputKeys.ApplicantName] = L("Citizen", "مواطن").ToJson(),
            [WorkflowInputKeys.ApplicantEmiratesId] = string.Empty,
            [WorkflowInputKeys.ApplicantEmail] = "citizen@example.test",
        }, CancellationToken.None));

    private IReadOnlyList<string> Statuses(Guid applicationId) =>
        [.. _host.Bus.Of<SetApplicationStatusMessage>().Where(s => s.ApplicationId == applicationId).Select(s => s.Status)];

    private HumanTask OpenTask(Guid applicationId) =>
        _host.Tasks.All.Single(t => t.ApplicationId == applicationId && t.Status == HumanTaskStatus.Open);

    private async Task CompleteTaskAsync(HumanTask task, string outcome, string? note = null)
    {
        Assert.True(task.Claim("officer-1", LocalizedText.Of(("en", "Officer")))
            .IsSuccess);
        Assert.True(task.Complete("officer-1", outcome, note, DateTimeOffset.UtcNow).IsSuccess);
        await _host.UseAsync(sp => sp.GetRequiredService<IWorkflowEngine>().ResumeHumanTaskAsync(task.Id, CancellationToken.None));
    }

    [Fact]
    public async Task Standard_approval_with_fee_pays_returns_for_correction_and_approves()
    {
        var deployment = await DeployAsync(Sample());
        var app = Guid.NewGuid();

        await StartAsync(deployment.DefinitionId, app, fee: 150);

        await ElsaHost.EventuallyAsync(() => _host.Bus.Of<RequestApplicationPayment>().Any(p => p.ApplicationId == app), "payment requested");
        Assert.Equal(["PendingPayment"], Statuses(app));
        Assert.Equal(150m, _host.Bus.Of<RequestApplicationPayment>().Single().Amount);
        Assert.Empty(_host.Tasks.All);

        await _host.UseAsync(sp => sp.GetRequiredService<IWorkflowEngine>().SignalPaymentCompletedAsync(app, CancellationToken.None));
        await ElsaHost.EventuallyAsync(() => _host.Tasks.All.Count == 1, "review task created after payment");
        Assert.Equal(["PendingPayment", "UnderReview"], Statuses(app));

        var review = OpenTask(app);
        Assert.Equal("officer", review.Queue);
        Assert.Equal("مراجعة الطلب", review.Title.Get("ar"));
        Assert.Equal(["Approve", "Reject", "ReturnForCorrection"], review.Outcomes.Select(o => o.Code));
        Assert.True(review.Outcomes.Single(o => o.Code == "Reject").RequiresNote);
        Assert.NotNull(review.DueAt);

        // Loop: return for correction → wait → back to review.
        await CompleteTaskAsync(review, "ReturnForCorrection", "Attach the attested certificate.");
        await ElsaHost.EventuallyAsync(() => Statuses(app).Count == 3, "returned for correction");
        Assert.Equal("ReturnedForCorrection", Statuses(app)[^1]);
        Assert.Equal("Attach the attested certificate.", _host.Bus.Of<SetApplicationStatusMessage>()[^1].Note);

        await _host.UseAsync(sp => sp.GetRequiredService<IWorkflowEngine>().SignalResubmittedAsync(app, CancellationToken.None));
        await ElsaHost.EventuallyAsync(() => _host.Tasks.All.Count == 2, "second review task after resubmission");
        Assert.Equal(["PendingPayment", "UnderReview", "ReturnedForCorrection", "UnderReview"], Statuses(app));

        await CompleteTaskAsync(OpenTask(app), "Approve");
        await ElsaHost.EventuallyAsync(() => Statuses(app).Count == 5, "approved");
        Assert.Equal("Approved", Statuses(app)[^1]);
        Assert.Single(_host.Bus.Of<RequestApplicationPayment>()); // the loop did not pass through payment again

        await ElsaHost.EventuallyAsync(() => _host.InstanceStatusAsync(app).Result == WorkflowStatus.Finished, "instance finished");
        Assert.Equal(WorkflowSubStatus.Finished, await _host.InstanceSubStatusAsync(app));
    }

    [Fact]
    public async Task Without_a_fee_the_branches_merge_and_review_starts_directly()
    {
        var deployment = await DeployAsync(Sample());
        var app = Guid.NewGuid();

        await StartAsync(deployment.DefinitionId, app, fee: 0);

        await ElsaHost.EventuallyAsync(() => _host.Tasks.All.Count == 1, "review task created");
        Assert.Equal(["UnderReview"], Statuses(app));
        Assert.Empty(_host.Bus.Of<RequestApplicationPayment>());

        await CompleteTaskAsync(OpenTask(app), "Reject", "Not eligible.");
        await ElsaHost.EventuallyAsync(() => Statuses(app).Count == 2, "rejected");
        Assert.Equal("Rejected", Statuses(app)[^1]);
        Assert.Equal("Not eligible.", _host.Bus.Of<SetApplicationStatusMessage>()[^1].Note);
        await ElsaHost.EventuallyAsync(() => _host.InstanceStatusAsync(app).Result == WorkflowStatus.Finished, "instance finished");
    }

    [Fact]
    public async Task Two_level_review_with_send_back_and_notification()
    {
        static TaskStep Review(string id, string queue, params (string Code, string? Next)[] outcomes) => new()
        {
            Id = id,
            Title = L($"Review ({queue})", "مراجعة"),
            Queue = queue,
            Outcomes = [.. outcomes.Select(o => new TaskStepOutcome { Code = o.Code, Label = L(o.Code, o.Code), RequiresNote = o.Code == "SendBack", Next = o.Next })],
        };

        var process = new ProcessDefinition
        {
            Id = "two-level-review",
            Name = L("Two-level review", "مراجعة على مستويين"),
            Start = "under-review",
            Steps =
            [
                new StatusStep { Id = "under-review", Status = "UnderReview", Next = "officer-review" },
                Review("officer-review", "officer", ("Recommend", "manager-review"), ("Reject", "rejected")),
                Review("manager-review", "manager", ("Approve", "notify"), ("SendBack", "officer-review")),
                new NotificationStep { Id = "notify", NotificationType = "Approval", Title = L("Approved", "تمت الموافقة"), Body = L("Your application is approved.", "تمت الموافقة على طلبك."), Next = "approved" },
                new StatusStep { Id = "approved", Status = "Approved" },
                new StatusStep { Id = "rejected", Status = "Rejected", IncludeTaskNote = true },
            ],
        };
        Assert.True(ProcessValidator.Validate(process, ["ar", "en"]).IsValid);

        var deployment = await DeployAsync(process);
        var app = Guid.NewGuid();
        await StartAsync(deployment.DefinitionId, app, fee: 0);

        await ElsaHost.EventuallyAsync(() => _host.Tasks.All.Count == 1, "officer task");
        await CompleteTaskAsync(OpenTask(app), "Recommend");
        await ElsaHost.EventuallyAsync(() => _host.Tasks.All.Count == 2, "manager task");
        Assert.Equal("manager", OpenTask(app).Queue);

        await CompleteTaskAsync(OpenTask(app), "SendBack", "Check the dates.");          // backward connection to an earlier task
        await ElsaHost.EventuallyAsync(() => _host.Tasks.All.Count == 3, "officer task again");
        Assert.Equal("officer", OpenTask(app).Queue);

        await CompleteTaskAsync(OpenTask(app), "Recommend");
        await ElsaHost.EventuallyAsync(() => _host.Tasks.All.Count == 4, "manager task again");
        await CompleteTaskAsync(OpenTask(app), "Approve");

        await ElsaHost.EventuallyAsync(() => Statuses(app).Contains("Approved"), "approved");
        var notification = Assert.Single(_host.Bus.Of<SendNotificationMessage>());
        Assert.Equal("Approval", notification.Type);
        Assert.Equal("تمت الموافقة", notification.Title["ar"]);
        Assert.Equal(["UnderReview", "Approved"], Statuses(app));
    }

    [Fact]
    public async Task Redeploying_creates_a_new_engine_version()
    {
        var first = await DeployAsync(Sample());
        var second = await DeployAsync(Sample() with { Name = L("Standard approval v2", "الموافقة القياسية ٢") });

        Assert.Equal("standard-approval", second.DefinitionId);
        Assert.True(second.EngineVersion > first.EngineVersion, $"{first.EngineVersion} → {second.EngineVersion}");
    }

    [Fact]
    public async Task Code_first_platform_workflows_are_never_overwritten()
    {
        // Bypass the validator's reserved-prefix rule to hit the deployer's own guard.
        await _host.UseAsync(async sp =>
        {
            var publisher = sp.GetRequiredService<Elsa.Workflows.Management.IWorkflowDefinitionPublisher>();
            var handMade = await publisher.NewAsync();
            handMade.DefinitionId = "hand-made";
            await publisher.PublishAsync(handMade);
        });

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => DeployAsync(Sample() with { Id = "hand-made" }));
        Assert.Contains("not generated from a DSP process", error.Message);
    }

    [Fact]
    public async Task A_process_status_travels_with_its_stage()
    {
        var sample = Sample();
        var process = sample with
        {
            Statuses = [new ProcessStatusDefinition { Code = "initial-check", Stage = "UnderReview", InternalName = L("Initial check", "الفحص الأولي"), ExternalName = L("We are checking your application", "نراجع طلبك") }],
            Steps = [.. sample.Steps.Select(s => s.Id == "under-review" ? ((StatusStep)s) with { StatusCode = "initial-check" } : s)],
        };
        var deployment = await DeployAsync(process);
        var app = Guid.NewGuid();

        await StartAsync(deployment.DefinitionId, app, fee: 0);

        await ElsaHost.EventuallyAsync(() => Statuses(app).Contains("UnderReview"), "under review");
        var message = _host.Bus.Of<SetApplicationStatusMessage>().Single(s => s.ApplicationId == app && s.Status == "UnderReview");
        Assert.Equal("initial-check", message.Label?.Code);
        Assert.Equal("Initial check", message.Label?.Internal["en"]);
        Assert.Equal("نراجع طلبك", message.Label?.External["ar"]);
    }
}
