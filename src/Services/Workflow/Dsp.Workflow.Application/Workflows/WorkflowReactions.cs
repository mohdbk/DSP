using System.Globalization;
using Dsp.Contracts.Applications;
using Dsp.Contracts.Workflow;
using Dsp.Platform.Application.Abstractions;
using Dsp.Platform.Application.Messaging;
using Dsp.Platform.Domain;
using Dsp.Platform.Domain.Localization;
using Dsp.Workflow.Application.Abstractions;

namespace Dsp.Workflow.Application.Workflows;

/// <summary>Platform default when a service version names no workflow.</summary>
public static class DefaultWorkflows
{
    public const string Approval = Dsp.Contracts.Workflow.PlatformWorkflows.DefaultApproval;
}

public sealed record StartApplicationWorkflowCommand(ApplicationSubmitted Submission) : ICommand<string>;

internal sealed class StartApplicationWorkflowHandler(IWorkflowEngine engine, IApplicationDataStore applicationData, IEventBus bus, IUnitOfWork unitOfWork, TimeProvider clock)
    : ICommandHandler<StartApplicationWorkflowCommand, string>
{
    public async Task<Result<string>> Handle(StartApplicationWorkflowCommand command, CancellationToken cancellationToken)
    {
        var s = command.Submission;
        var definitionId = string.IsNullOrWhiteSpace(s.WorkflowDefinitionId) ? DefaultWorkflows.Approval : s.WorkflowDefinitionId;

        // All values as strings: they survive workflow-state serialisation unchanged.
        var input = new Dictionary<string, object>
        {
            [WorkflowInputKeys.ApplicationId] = s.ApplicationId.ToString(),
            [WorkflowInputKeys.ReferenceNumber] = s.ReferenceNumber,
            [WorkflowInputKeys.ServiceId] = s.ServiceId.ToString(),
            [WorkflowInputKeys.ServiceVersion] = s.ServiceVersion.ToString(CultureInfo.InvariantCulture),
            [WorkflowInputKeys.ServiceCode] = s.ServiceCode,
            [WorkflowInputKeys.ServiceName] = LocalizedText.From(s.ServiceName).ToJson(),
            [WorkflowInputKeys.Fee] = s.Fee.ToString(CultureInfo.InvariantCulture),
            [WorkflowInputKeys.Currency] = s.Currency,
            [WorkflowInputKeys.ApplicantUserId] = s.Applicant.UserId,
            [WorkflowInputKeys.ApplicantName] = LocalizedText.From(s.Applicant.Name).ToJson(),
            [WorkflowInputKeys.ApplicantEmiratesId] = s.Applicant.EmiratesId ?? string.Empty,
            [WorkflowInputKeys.ApplicantEmail] = s.Applicant.Email ?? string.Empty,
            [WorkflowInputKeys.ApplicantType] = s.OnBehalfOf is null ? "person" : "organization",
            [WorkflowInputKeys.OrganizationId] = s.OnBehalfOf?.OrganizationId.ToString() ?? string.Empty,
            [WorkflowInputKeys.OrganizationVersion] = s.OnBehalfOf?.Version.ToString(CultureInfo.InvariantCulture) ?? string.Empty,
            [WorkflowInputKeys.OrganizationName] = s.OnBehalfOf is { } o ? LocalizedText.From(o.Name).ToJson() : string.Empty,
            [WorkflowInputKeys.RegistryItemId] = s.RegistryItemId?.ToString() ?? string.Empty,
            [WorkflowInputKeys.HasSubjectItem] = s.RegistryItemId is null ? "false" : "true",
        };

        // Saved before the engine starts: the first steps may already need it.
        await applicationData.SetAsync(s.ApplicationId, s.Data ?? "{}", clock.GetUtcNow(), cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var instanceId = await engine.StartApplicationWorkflowAsync(definitionId, s.ApplicationId, input, cancellationToken);
        await bus.PublishAsync(new ApplicationWorkflowStarted(s.ApplicationId, definitionId, instanceId, clock.GetUtcNow()), cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return instanceId;
    }
}

public sealed record SignalPaymentCompletedCommand(Guid ApplicationId) : ICommand<Unit>;

internal sealed class SignalPaymentCompletedHandler(IWorkflowEngine engine) : ICommandHandler<SignalPaymentCompletedCommand, Unit>
{
    public async Task<Result<Unit>> Handle(SignalPaymentCompletedCommand command, CancellationToken cancellationToken)
    {
        await engine.SignalPaymentCompletedAsync(command.ApplicationId, cancellationToken);
        return Unit.Value;
    }
}

public sealed record SignalResubmittedCommand(Guid ApplicationId, string? Data = null) : ICommand<Unit>;

internal sealed class SignalResubmittedHandler(IWorkflowEngine engine, IApplicationDataStore applicationData, IUnitOfWork unitOfWork, TimeProvider clock)
    : ICommandHandler<SignalResubmittedCommand, Unit>
{
    public async Task<Result<Unit>> Handle(SignalResubmittedCommand command, CancellationToken cancellationToken)
    {
        if (command.Data is { } data)
        {
            await applicationData.SetAsync(command.ApplicationId, data, clock.GetUtcNow(), cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        await engine.SignalResubmittedAsync(command.ApplicationId, cancellationToken);
        return Unit.Value;
    }
}

public sealed record ResumeHumanTaskCommand(Guid TaskId) : ICommand<Unit>;

internal sealed class ResumeHumanTaskHandler(IWorkflowEngine engine) : ICommandHandler<ResumeHumanTaskCommand, Unit>
{
    public async Task<Result<Unit>> Handle(ResumeHumanTaskCommand command, CancellationToken cancellationToken)
    {
        await engine.ResumeHumanTaskAsync(command.TaskId, cancellationToken);
        return Unit.Value;
    }
}

public sealed record CancelApplicationWorkflowCommand(Guid ApplicationId) : ICommand<Unit>;

internal sealed class CancelApplicationWorkflowHandler(IWorkflowEngine engine, IHumanTaskRepository tasks, IUnitOfWork unitOfWork, TimeProvider clock)
    : ICommandHandler<CancelApplicationWorkflowCommand, Unit>
{
    public async Task<Result<Unit>> Handle(CancelApplicationWorkflowCommand command, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        foreach (var task in await tasks.ListActiveByApplicationAsync(command.ApplicationId, cancellationToken))
        {
            task.Cancel(now);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        await engine.CancelApplicationWorkflowsAsync(command.ApplicationId, cancellationToken);
        return Unit.Value;
    }
}
