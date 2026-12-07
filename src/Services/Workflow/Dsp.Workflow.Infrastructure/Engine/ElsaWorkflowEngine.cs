using Dsp.Workflow.Application.Abstractions;
using Dsp.Workflow.Infrastructure.Engine.Activities;
using Elsa.Common.Models;
using Elsa.Workflows.Helpers;
using Elsa.Workflows.Management;
using Elsa.Workflows.Management.Filters;
using Elsa.Workflows.Models;
using Elsa.Workflows.Runtime;
using Elsa.Workflows.Runtime.Messages;
using Microsoft.Extensions.Logging;

namespace Dsp.Workflow.Infrastructure.Engine;

/// <summary>Adapter from the application's <see cref="IWorkflowEngine"/> port to Elsa 3.</summary>
internal sealed class ElsaWorkflowEngine(
    IWorkflowRuntime runtime,
    IStimulusSender stimulusSender,
    IWorkflowInstanceStore instanceStore,
    IWorkflowCancellationService cancellationService,
    ILogger<ElsaWorkflowEngine> logger) : IWorkflowEngine
{
    private static readonly string HumanTaskType = ActivityTypeNameHelper.GenerateTypeName<HumanTask>();
    private static readonly string WaitForPaymentType = ActivityTypeNameHelper.GenerateTypeName<WaitForPayment>();
    private static readonly string WaitForResubmissionType = ActivityTypeNameHelper.GenerateTypeName<WaitForResubmission>();

    public async Task<string> StartApplicationWorkflowAsync(string definitionId, Guid applicationId, IReadOnlyDictionary<string, object> input, CancellationToken cancellationToken)
    {
        var correlationId = applicationId.ToString();

        // Idempotency: ApplicationSubmitted can be redelivered.
        var existing = await instanceStore.FindAsync(new WorkflowInstanceFilter { CorrelationId = correlationId }, cancellationToken);
        if (existing is not null)
        {
            logger.LogInformation("Workflow {InstanceId} already exists for application {ApplicationId}", existing.Id, applicationId);
            return existing.Id;
        }

        var client = await runtime.CreateClientAsync(cancellationToken);
        var response = await client.CreateAndRunInstanceAsync(new CreateAndRunWorkflowInstanceRequest
        {
            WorkflowDefinitionHandle = WorkflowDefinitionHandle.ByDefinitionId(definitionId, VersionOptions.Published),
            CorrelationId = correlationId,
            Input = input.ToDictionary(kv => kv.Key, kv => kv.Value),
        }, cancellationToken);

        logger.LogInformation("Started workflow {DefinitionId} instance {InstanceId} for application {ApplicationId} ({Status})",
            definitionId, response.WorkflowInstanceId, applicationId, response.Status);
        return response.WorkflowInstanceId;
    }

    public Task ResumeHumanTaskAsync(Guid taskId, CancellationToken cancellationToken) =>
        SendAsync(HumanTaskType, new HumanTaskStimulus(taskId.ToString()), cancellationToken);

    public Task SignalPaymentCompletedAsync(Guid applicationId, CancellationToken cancellationToken) =>
        SendAsync(WaitForPaymentType, new PaymentCompletedStimulus(applicationId.ToString()), cancellationToken);

    public Task SignalResubmittedAsync(Guid applicationId, CancellationToken cancellationToken) =>
        SendAsync(WaitForResubmissionType, new ResubmissionStimulus(applicationId.ToString()), cancellationToken);

    public Task FireTimerAsync(Guid timerId, CancellationToken cancellationToken) =>
        SendAsync(StepTimers.BookmarkName, new TimerStimulus(timerId.ToString()), cancellationToken);

    public async Task CancelApplicationWorkflowsAsync(Guid applicationId, CancellationToken cancellationToken)
    {
        var instances = await instanceStore.FindManyAsync(new WorkflowInstanceFilter { CorrelationId = applicationId.ToString() }, cancellationToken);
        var count = await cancellationService.CancelWorkflowsAsync(instances.Select(i => i.Id), cancellationToken);
        logger.LogInformation("Cancelled {Count} workflow instance(s) for application {ApplicationId}", count, applicationId);
    }

    private async Task SendAsync(string activityType, object stimulus, CancellationToken cancellationToken)
    {
        // Stimuli that arrive before the bookmark exists are queued by Elsa's bookmark queue and delivered later.
        var result = await stimulusSender.SendAsync(activityType, stimulus, cancellationToken: cancellationToken);
        logger.LogInformation("Sent {ActivityType} stimulus {@Stimulus}: {Result}", activityType, stimulus, result);
    }
}
