using Dsp.Platform.Domain.Conditions;
using Dsp.Contracts.Registry;
using Dsp.Contracts.Workflow;
using Dsp.Platform.Domain.Localization;
using Dsp.Workflow.Application.Abstractions;
using Dsp.Workflow.Domain.Processes;
using Microsoft.Extensions.DependencyInjection;
using SendNotificationMessage = Dsp.Contracts.Notifications.SendNotification;

namespace Dsp.Workflow.Engine.Tests;

/// <summary>Registry steps and representative notifications on a real Elsa runtime.</summary>
public sealed class RegistryStepTests : IAsyncLifetime
{
    private ElsaHost _host = null!;

    public async Task InitializeAsync() => _host = await ElsaHost.StartAsync();

    public async Task DisposeAsync() => await _host.DisposeAsync();

    private static LocalizedText L(string en) => LocalizedText.Of(("en", en), ("ar", en));

    private async Task RunAsync(ProcessDefinition process, Guid app, Guid? organizationId, Guid? subjectItem)
    {
        _host.ApplicationData.SetAsync(app, """{"principal":"Sony","renewal":{"years":3}}""", DateTimeOffset.UtcNow, CancellationToken.None).Wait();
        var deployment = await _host.UseAsync(sp => sp.GetRequiredService<IProcessDeployer>().DeployAsync(process, CancellationToken.None));
        await _host.UseAsync(sp => sp.GetRequiredService<IWorkflowEngine>().StartApplicationWorkflowAsync(deployment.DefinitionId, app, new Dictionary<string, object>
        {
            [WorkflowInputKeys.ApplicationId] = app.ToString(),
            [WorkflowInputKeys.ReferenceNumber] = "DSP-2026-000077",
            [WorkflowInputKeys.ServiceCode] = "AGN",
            [WorkflowInputKeys.Fee] = "250",
            [WorkflowInputKeys.Currency] = "AED",
            [WorkflowInputKeys.ApplicantUserId] = "citizen-1",
            [WorkflowInputKeys.ApplicantName] = L("Sara").ToJson(),
            [WorkflowInputKeys.ApplicantEmail] = string.Empty,
            [WorkflowInputKeys.ApplicantType] = organizationId is null ? "person" : "organization",
            [WorkflowInputKeys.OrganizationId] = organizationId?.ToString() ?? string.Empty,
            [WorkflowInputKeys.OrganizationName] = organizationId is null ? string.Empty : L("Acme").ToJson(),
            [WorkflowInputKeys.RegistryItemId] = subjectItem?.ToString() ?? string.Empty,
            [WorkflowInputKeys.HasSubjectItem] = subjectItem is null ? "false" : "true",
        }, CancellationToken.None));
    }

    [Fact]
    public async Task Issues_to_the_organisation_applied_for_with_the_application_data_and_notifies_its_representatives()
    {
        var process = new ProcessDefinition
        {
            Id = "agency-registration",
            Name = L("Agency"),
            Start = "who",
            Steps =
            [
                new ConditionStep { Id = "who", Condition = new ProcessCondition("applicantType", ConditionOperator.Equal, "organization"), Then = "issue", Else = "approve" },
                new RegistryStep { Id = "issue", Action = RegistryAction.Issue, ItemType = "commercial-agency", Next = "notify" },
                new NotificationStep { Id = "notify", Audience = NotificationAudience.Representatives, Title = L("Issued"), Body = L("Your agency was registered."), Next = "approve" },
                new StatusStep { Id = "approve", Status = "Approved" },
            ],
        };
        var app = Guid.NewGuid();
        var org = Guid.NewGuid();

        await RunAsync(process, app, org, null);

        await ElsaHost.EventuallyAsync(() => _host.Bus.Of<NotifyOrganizationRepresentatives>().Any(), "representatives notified");
        var issue = Assert.Single(_host.Bus.Of<IssueRegistryItem>());
        Assert.Equal(("commercial-agency", "Entity", org.ToString()), (issue.TypeCode, issue.HolderKind, issue.HolderId));
        Assert.Equal("Acme", issue.HolderName["en"]);
        Assert.Equal("""{"principal":"Sony","renewal":{"years":3}}""", issue.Data);
        Assert.Equal(app, issue.ApplicationId);
        Assert.Null(issue.ParentItemId);
        Assert.Equal(org, _host.Bus.Of<NotifyOrganizationRepresentatives>().Single().OrganizationId);
        Assert.Empty(_host.Bus.Of<SendNotificationMessage>()); // not to the applicant alone
    }

    [Fact]
    public async Task Person_applications_get_person_items_and_applicant_notifications()
    {
        var process = new ProcessDefinition
        {
            Id = "equivalency",
            Name = L("Equivalency"),
            Start = "issue",
            Steps =
            [
                new RegistryStep { Id = "issue", Action = RegistryAction.Issue, ItemType = "equivalency-certificate", Next = "notify" },
                new NotificationStep { Id = "notify", Audience = NotificationAudience.Representatives, Title = L("Issued"), Body = L("Done."), Next = "approve" },
                new StatusStep { Id = "approve", Status = "Approved" },
            ],
        };
        var app = Guid.NewGuid();

        await RunAsync(process, app, null, null);

        await ElsaHost.EventuallyAsync(() => _host.Bus.Of<SendNotificationMessage>().Any(), "applicant notified (no organisation)");
        var issue = Assert.Single(_host.Bus.Of<IssueRegistryItem>());
        Assert.Equal(("Person", "citizen-1", "Sara"), (issue.HolderKind, issue.HolderId, issue.HolderName["en"]));
        Assert.Empty(_host.Bus.Of<NotifyOrganizationRepresentatives>());
    }

    [Fact]
    public async Task Acts_on_the_item_the_application_is_about()
    {
        var process = new ProcessDefinition
        {
            Id = "renew-and-branch",
            Name = L("Renew"),
            Start = "renew",
            Steps =
            [
                new RegistryStep { Id = "renew", Action = RegistryAction.Renew, Months = 24, Next = "branch" },
                new RegistryStep { Id = "branch", Action = RegistryAction.Issue, ItemType = "branch", UnderSubjectItem = true, Next = "amend" },
                new RegistryStep { Id = "amend", Action = RegistryAction.Amend, Next = "suspend" },
                new RegistryStep { Id = "suspend", Action = RegistryAction.Suspend, Note = "Inspection", Next = "approve" },
                new StatusStep { Id = "approve", Status = "Approved" },
            ],
        };
        var app = Guid.NewGuid();
        var licence = Guid.NewGuid();

        await RunAsync(process, app, Guid.NewGuid(), licence);

        await ElsaHost.EventuallyAsync(() => _host.Bus.Of<ChangeRegistryItemStatus>().Any(), "status change sent");
        var renew = Assert.Single(_host.Bus.Of<RenewRegistryItem>());
        Assert.Equal((licence, 24), (renew.ItemId, renew.Months));
        Assert.Equal(licence, Assert.Single(_host.Bus.Of<IssueRegistryItem>()).ParentItemId);
        Assert.Equal(licence, Assert.Single(_host.Bus.Of<AmendRegistryItem>()).ItemId);
        var status = Assert.Single(_host.Bus.Of<ChangeRegistryItemStatus>());
        Assert.Equal(("Suspended", "Inspection"), (status.Status, status.Note));
    }

    [Fact]
    public async Task Payment_requests_for_an_organisation_name_it_so_its_representatives_can_pay()
    {
        var process = new ProcessDefinition
        {
            Id = "pay-for-org",
            Name = L("Pay"),
            Start = "pay",
            Steps = [new PaymentStep { Id = "pay", Next = "approve" }, new StatusStep { Id = "approve", Status = "Approved" }],
        };
        var app = Guid.NewGuid();
        var org = Guid.NewGuid();

        await RunAsync(process, app, org, null);

        await ElsaHost.EventuallyAsync(() => _host.Bus.Of<RequestApplicationPayment>().Any(), "payment requested");
        var request = _host.Bus.Of<RequestApplicationPayment>().Single();
        Assert.Equal((org, "AGN", 250m), (request.OrganizationId, request.ServiceCode, request.Amount));
    }

    [Fact]
    public async Task The_applicant_chooses_the_term_and_pays_per_year()
    {
        var process = new ProcessDefinition
        {
            Id = "renew-years",
            Name = L("Renew"),
            Start = "pay",
            Steps =
            [
                new PaymentStep { Id = "pay", QuantityField = "renewal/years", Next = "renew" },
                new RegistryStep { Id = "renew", Action = RegistryAction.Renew, TermField = "renewal/years", Next = "approve" },
                new StatusStep { Id = "approve", Status = "Approved" },
            ],
        };
        var app = Guid.NewGuid();
        var licence = Guid.NewGuid();

        await RunAsync(process, app, Guid.NewGuid(), licence);

        await ElsaHost.EventuallyAsync(() => _host.Bus.Of<RequestApplicationPayment>().Any(), "payment requested");
        Assert.Equal(750m, _host.Bus.Of<RequestApplicationPayment>().Single().Amount); // 250 × 3 years
        await _host.UseAsync(sp => sp.GetRequiredService<IWorkflowEngine>().SignalPaymentCompletedAsync(app, CancellationToken.None));
        await ElsaHost.EventuallyAsync(() => _host.Bus.Of<RenewRegistryItem>().Any(), "renewal sent");
        Assert.Equal(36, _host.Bus.Of<RenewRegistryItem>().Single().Months);
    }

    [Fact]
    public async Task Approved_registrations_register_the_entity_with_the_application_data()
    {
        var process = new ProcessDefinition
        {
            Id = "entity-registration-test",
            Name = L("Registration"),
            Start = "register",
            Steps = [new RegistryStep { Id = "register", Action = RegistryAction.RegisterEntity, Next = "approve" }, new StatusStep { Id = "approve", Status = "Approved" }],
        };
        var app = Guid.NewGuid();

        await RunAsync(process, app, null, null);

        await ElsaHost.EventuallyAsync(() => _host.Bus.Of<RegisterEntityFromApplication>().Any(), "registration sent");
        var command = _host.Bus.Of<RegisterEntityFromApplication>().Single();
        Assert.Equal((app, "DSP-2026-000077", "citizen-1", "Sara"), (command.ApplicationId, command.ReferenceNumber, command.ApplicantUserId, command.ApplicantName["en"]));
        Assert.Contains("\"principal\":\"Sony\"", command.Data);
    }

    [Fact]
    public async Task Representative_steps_change_the_entity_the_application_is_for()
    {
        var process = new ProcessDefinition
        {
            Id = "representatives-test",
            Name = L("Representatives"),
            Start = "add",
            Steps =
            [
                new RegistryStep { Id = "add", Action = RegistryAction.AddRepresentative, Next = "transfer" },
                new RegistryStep { Id = "transfer", Action = RegistryAction.TransferOwnership, PreviousOwnerRole = "partner", Next = "approve" },
                new StatusStep { Id = "approve", Status = "Approved" },
            ],
        };
        var (app, org) = (Guid.NewGuid(), Guid.NewGuid());

        await RunAsync(process, app, org, null);

        await ElsaHost.EventuallyAsync(() => _host.Bus.Of<ChangeEntityRepresentatives>().Count() == 2, "changes sent");
        var changes = _host.Bus.Of<ChangeEntityRepresentatives>().ToList();
        Assert.Equal([("add", (string?)null), ("transferOwnership", "partner")], changes.Select(c => (c.Action, c.PreviousOwnerRole)));
        Assert.All(changes, c => Assert.Equal((org, app, "DSP-2026-000077"), (c.EntityId, c.ApplicationId, c.ReferenceNumber)));
        Assert.Contains("\"principal\":\"Sony\"", changes[0].Data);
    }

    [Fact]
    public async Task Conditions_test_form_fields_with_all_or_any()
    {
        // Application data in RunAsync: {"principal":"Sony","renewal":{"years":3}}
        ProcessDefinition Branch(string id, ConditionMatch match, params ProcessCondition[] conditions) => new()
        {
            Id = id,
            Name = L(id),
            Start = "check",
            Steps =
            [
                new ConditionStep { Id = "check", Conditions = conditions, Match = match, Then = "yes", Else = "no" },
                new StatusStep { Id = "yes", Status = "Approved" },
                new StatusStep { Id = "no", Status = "Rejected" },
            ],
        };
        var years = new ProcessCondition("field", ConditionOperator.GreaterThan, "1") { Field = "renewal/years" };
        var sony = new ProcessCondition("field", ConditionOperator.Equal, "sony") { Field = "principal" };
        var missing = new ProcessCondition("field", ConditionOperator.IsSet, null) { Field = "renewal/reason" };

        async Task<string> RunAndGetStatus(ProcessDefinition process)
        {
            var app = Guid.NewGuid();
            await RunAsync(process, app, null, null);
            await ElsaHost.EventuallyAsync(() => _host.Bus.Of<SetApplicationStatus>().Any(x => x.ApplicationId == app), "status");
            return _host.Bus.Of<SetApplicationStatus>().Single(x => x.ApplicationId == app).Status;
        }

        Assert.Equal("Approved", await RunAndGetStatus(Branch("all-true", ConditionMatch.All, years, sony)));
        Assert.Equal("Rejected", await RunAndGetStatus(Branch("all-false", ConditionMatch.All, years, missing)));
        Assert.Equal("Approved", await RunAndGetStatus(Branch("any-true", ConditionMatch.Any, missing, sony)));
    }

    [Fact]
    public async Task External_calls_save_their_answer_for_conditions_and_failures_take_the_error_path()
    {
        _host.External.Add(Dsp.Workflow.Domain.Connectors.RestConnector.Create("licensing", L("Licensing"), "https://licensing.test/api", null, 5, "admin", DateTimeOffset.UtcNow).Value);
        _host.External.Answers["/licences/AGN/DSP-2026-000077?principal=Sony"] = new RestCallResult(200, """{"licence":{"active":true,"activities":["4610"]}}""", null);
        _host.External.Answers["/licences/AGN/missing"] = new RestCallResult(404, """{"message":"not found"}""", "The system answered 404.");
        ProcessDefinition Process(string id, string path, IReadOnlyList<int>? accept = null) => new()
        {
            Id = id,
            Name = L(id),
            Start = "call",
            Steps =
            [
                new RestStep { Id = "call", Connector = "licensing", Path = path, AcceptStatuses = accept, Next = "check", OnError = "manual" },
                new ConditionStep
                {
                    Id = "check", Then = "yes", Else = "no",
                    Conditions = [new ProcessCondition("stepResult", ConditionOperator.Equal, "true") { Step = "call", Field = "body/licence/active" },
                                  new ProcessCondition("stepResult", ConditionOperator.Contains, "4610") { Step = "call", Field = "body/licence/activities" }],
                },
                new StatusStep { Id = "yes", Status = "Approved" },
                new StatusStep { Id = "no", Status = "Rejected" },
                new StatusStep { Id = "manual", Status = "UnderReview" },
            ],
        };

        async Task<string> Run(ProcessDefinition process)
        {
            var app = Guid.NewGuid();
            await RunAsync(process, app, null, null);
            await ElsaHost.EventuallyAsync(() => _host.Bus.Of<SetApplicationStatus>().Any(x => x.ApplicationId == app), "status");
            return _host.Bus.Of<SetApplicationStatus>().Single(x => x.ApplicationId == app).Status;
        }

        Assert.Equal("Approved", await Run(Process("rest-ok", "/licences/{fact:serviceCode}/{fact:referenceNumber}?principal={field:principal}")));
        Assert.Equal("UnderReview", await Run(Process("rest-404", "/licences/AGN/missing")));          // error status → error path
        Assert.Equal("Rejected", await Run(Process("rest-404-accepted", "/licences/AGN/missing", [404]))); // accepted → conditions see no licence
        Assert.Equal("UnderReview", await Run(Process("rest-down", "/licences/AGN/unknown")));          // unreachable → error path
    }

    [Fact]
    public async Task External_calls_are_retried_after_transient_failures_only()
    {
        _host.External.Add(Dsp.Workflow.Domain.Connectors.RestConnector.Create("licensing-retry", L("Licensing"), "https://licensing.test/api", null, 5, "admin", DateTimeOffset.UtcNow).Value);
        var busy = new RestCallResult(503, null, "The system answered 503.") { RetryAfter = TimeSpan.FromMilliseconds(50) };
        _host.External.Sequences["/flaky"] = new([busy, busy with { Status = 0, Error = "unreachable" }, new RestCallResult(200, """{"ok":true}""", null)]);
        _host.External.Sequences["/always-busy"] = new([busy, busy, busy, busy]);
        _host.External.Answers["/gone"] = new RestCallResult(404, null, "The system answered 404.");
        ProcessDefinition Process(string id, string path, int retries) => new()
        {
            Id = id,
            Name = L(id),
            Start = "call",
            Steps =
            [
                new RestStep { Id = "call", Connector = "licensing-retry", Path = path, Retries = retries, Next = "done", OnError = "manual" },
                new StatusStep { Id = "done", Status = "Approved" },
                new StatusStep { Id = "manual", Status = "UnderReview" },
            ],
        };

        async Task<(string Status, int Calls)> Run(ProcessDefinition process, string path)
        {
            var before = _host.External.Calls.Count(c => c.Path == path);
            var app = Guid.NewGuid();
            await RunAsync(process, app, null, null);
            await ElsaHost.EventuallyAsync(() => _host.Bus.Of<SetApplicationStatus>().Any(x => x.ApplicationId == app), "status");
            return (_host.Bus.Of<SetApplicationStatus>().Single(x => x.ApplicationId == app).Status, _host.External.Calls.Count(c => c.Path == path) - before);
        }

        Assert.Equal(("Approved", 3), await Run(Process("retry-recovers", "/flaky", 2), "/flaky"));             // 503 (Retry-After), no answer, then 200
        Assert.Equal(("UnderReview", 2), await Run(Process("retry-gives-up", "/always-busy", 1), "/always-busy")); // retries spent → error path
        Assert.Equal(("UnderReview", 1), await Run(Process("retry-not-for-404", "/gone", 3), "/gone"));          // a real answer is never repeated
    }

    [Fact]
    public async Task Certificate_steps_send_the_application_snapshot()
    {
        var process = new ProcessDefinition
        {
            Id = "certificate", Name = L("Certificate"), Start = "issue",
            Steps = [new CertificateStep { Id = "issue", Template = "equivalency-certificate", Next = "done" }, new StatusStep { Id = "done", Status = "Approved" }],
        };
        var app = Guid.NewGuid();
        await RunAsync(process, app, null, null);
        await ElsaHost.EventuallyAsync(() => _host.Bus.Of<Dsp.Contracts.Documents.IssueCertificate>().Any(x => x.ApplicationId == app), "certificate request");
        var request = _host.Bus.Of<Dsp.Contracts.Documents.IssueCertificate>().Single(x => x.ApplicationId == app);
        Assert.Equal(("equivalency-certificate", "citizen-1", (Guid?)null, "Sara"), (request.TemplateCode, request.OwnerUserId, request.OrganizationId, request.HolderName["en"]));
        Assert.Contains("\"referenceNumber\":\"DSP-2026-000077\"", request.Data);
        Assert.Contains("\"principal\":\"Sony\"", request.Data);
        await ElsaHost.EventuallyAsync(() => _host.Bus.Of<SetApplicationStatus>().Any(x => x.ApplicationId == app), "continues");
    }
}
