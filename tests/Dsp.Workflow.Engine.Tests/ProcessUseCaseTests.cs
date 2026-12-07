using System.Text.Json;
using Dsp.Platform.Application.Messaging;
using Dsp.Platform.Domain;
using Dsp.Workflow.Application.Abstractions;
using Dsp.Workflow.Application.Processes;
using Dsp.Workflow.Domain.Processes;
using Microsoft.Extensions.DependencyInjection;
using SetApplicationStatusMessage = Dsp.Contracts.Workflow.SetApplicationStatus;

namespace Dsp.Workflow.Engine.Tests;

/// <summary>The Studio's use cases end to end: create → save drafts → validate → publish to Elsa → run → deactivate.</summary>
public sealed class ProcessUseCaseTests : IAsyncLifetime
{
    private ElsaHost _host = null!;

    public async Task InitializeAsync() => _host = await ElsaHost.StartAsync();

    public async Task DisposeAsync() => await _host.DisposeAsync();

    private static JsonElement SampleJson(Func<string, string>? edit = null)
    {
        var json = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Samples", "standard-approval.process.json"));
        return JsonDocument.Parse(edit?.Invoke(json) ?? json).RootElement.Clone();
    }

    private Task<Result<TResult>> SendAsync<TCommand, TResult>(TCommand command)
        where TCommand : ICommand<TResult> =>
        _host.UseAsync(sp => sp.GetRequiredService<ICommandHandler<TCommand, TResult>>().Handle(command, CancellationToken.None));

    private Task<Result<TResult>> QueryAsync<TQuery, TResult>(TQuery query)
        where TQuery : IQuery<TResult> =>
        _host.UseAsync(sp => sp.GetRequiredService<IQueryHandler<TQuery, TResult>>().Handle(query, CancellationToken.None));

    private Task<Result<ProcessDto>> ActAsync(string id, ProcessAction action) =>
        SendAsync<ProcessActionCommand, ProcessDto>(new ProcessActionCommand(id, action));

    [Fact]
    public async Task Design_publish_run_and_deactivate()
    {
        // Create with a broken draft: saved, issues reported, publishing refused.
        var broken = SampleJson(j => j.Replace("\"start\": \"fee-due\"", "\"start\": \"nowhere\""));
        var created = await SendAsync<CreateProcessCommand, ProcessDto>(new CreateProcessCommand(broken));
        Assert.True(created.IsSuccess, created.IsFailure ? created.Error.Description : null);
        Assert.Contains(created.Value.DraftIssues, i => i.Code == "start-missing");

        var refused = await ActAsync("standard-approval", ProcessAction.Publish);
        Assert.Equal("Processes.Invalid", refused.Error.Code);
        Assert.Contains("start", refused.Error.Details!.Keys);

        // Fix and publish.
        var saved = await SendAsync<SaveProcessDraftCommand, ProcessDto>(new SaveProcessDraftCommand("standard-approval", SampleJson()));
        Assert.Empty(saved.Value.DraftIssues);

        var published = await ActAsync("standard-approval", ProcessAction.Publish);
        Assert.True(published.IsSuccess, published.IsFailure ? published.Error.Description : null);
        Assert.Equal(1, published.Value.Summary.PublishedVersion);
        Assert.Null(published.Value.Draft);
        Assert.NotNull(published.Value.Published);
        var engineVersion = Assert.Single(published.Value.Versions).EngineVersion;
        Assert.NotNull(engineVersion);

        // It runs.
        var app = Guid.NewGuid();
        await _host.UseAsync(sp => sp.GetRequiredService<IWorkflowEngine>().StartApplicationWorkflowAsync("standard-approval", app, new Dictionary<string, object>
        {
            [WorkflowInputKeys.ApplicationId] = app.ToString(),
            [WorkflowInputKeys.ReferenceNumber] = "DSP-2026-000077",
            [WorkflowInputKeys.ServiceName] = """{"en":"Svc","ar":"خدمة"}""",
            [WorkflowInputKeys.Fee] = "0",
            [WorkflowInputKeys.ApplicantUserId] = "citizen-1",
        }, CancellationToken.None));
        await ElsaHost.EventuallyAsync(() => _host.Tasks.All.Any(t => t.ApplicationId == app), "review task created");
        Assert.Contains(_host.Bus.Of<SetApplicationStatusMessage>(), s => s.ApplicationId == app && s.Status == "UnderReview");

        // Deactivate: Elsa no longer starts it; activate: published again and startable.
        var deactivated = await ActAsync("standard-approval", ProcessAction.Deactivate);
        Assert.False(deactivated.Value.Summary.IsActive);
        await Assert.ThrowsAnyAsync<Exception>(() => _host.UseAsync(sp => sp.GetRequiredService<IWorkflowEngine>()
            .StartApplicationWorkflowAsync("standard-approval", Guid.NewGuid(), new Dictionary<string, object>(), CancellationToken.None)));

        var activated = await ActAsync("standard-approval", ProcessAction.Activate);
        Assert.True(activated.Value.Summary.IsActive);
        Assert.True(activated.Value.Versions.Single().EngineVersion >= engineVersion);

        var again = Guid.NewGuid();
        await _host.UseAsync(sp => sp.GetRequiredService<IWorkflowEngine>().StartApplicationWorkflowAsync("standard-approval", again, new Dictionary<string, object>
        {
            [WorkflowInputKeys.ApplicationId] = again.ToString(),
            [WorkflowInputKeys.ReferenceNumber] = "DSP-2026-000078",
            [WorkflowInputKeys.ServiceName] = """{"en":"Svc","ar":"خدمة"}""",
            [WorkflowInputKeys.Fee] = "0",
            [WorkflowInputKeys.ApplicantUserId] = "citizen-1",
        }, CancellationToken.None));
        await ElsaHost.EventuallyAsync(() => _host.Tasks.All.Any(t => t.ApplicationId == again), "runs again after activation");
    }

    [Fact]
    public async Task Malformed_json_and_duplicates_are_validation_errors()
    {
        var unknownType = SampleJson(j => j.Replace("\"type\": \"payment\"", "\"type\": \"script\""));
        var malformed = await SendAsync<CreateProcessCommand, ProcessDto>(new CreateProcessCommand(unknownType));
        Assert.Equal("Processes.Malformed", malformed.Error.Code);

        Assert.True((await SendAsync<CreateProcessCommand, ProcessDto>(new CreateProcessCommand(SampleJson()))).IsSuccess);
        var duplicate = await SendAsync<CreateProcessCommand, ProcessDto>(new CreateProcessCommand(SampleJson()));
        Assert.Equal("Processes.Duplicate", duplicate.Error.Code);
    }

    [Fact]
    public async Task Validate_reports_issues_without_saving()
    {
        var result = await QueryAsync<ValidateProcessQuery, ProcessValidationResult>(
            new ValidateProcessQuery(SampleJson(j => j.Replace("\"queue\": \"officer\"", "\"queue\": \"Bad Queue\""))));

        Assert.False(result.Value.IsValid);
        Assert.Contains(result.Value.Errors, e => e.Code == "task-queue-invalid" && e.StepId == "review");
        Assert.Empty(_host.Processes.All);
    }

    [Fact]
    public async Task Designer_metadata_reflects_the_rules()
    {
        var metadata = (await QueryAsync<GetProcessDesignerMetadataQuery, ProcessDesignerMetadataDto>(new GetProcessDesignerMetadataQuery())).Value;

        Assert.Contains("waitForResubmission", metadata.StepTypes);
        Assert.Contains("rest", metadata.StepTypes);
        Assert.Contains("certificate", metadata.StepTypes);
        Assert.Equal(["ar", "en"], metadata.RequiredLanguages);
        Assert.Equal(["equal", "notEqual", "contains", "isSet", "isNotSet"], metadata.Facts.Single(f => f.Code == "currency").Operators);
        Assert.Contains("greaterThan", metadata.Facts.Single(f => f.Code == "field").Operators);
        Assert.Contains("greaterThan", metadata.Facts.Single(f => f.Code == "fee").Operators);
    }
}
