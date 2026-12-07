using Dsp.Contracts.Applications;
using Dsp.Contracts.Payments;
using Dsp.Contracts.Workflow;
using Dsp.Platform.Application.Messaging;
using Dsp.Platform.Domain;
using Dsp.Workflow.Application.Workflows;

namespace Dsp.Workflow.Infrastructure.Messaging;

// Thin adapters from integration messages to application commands. Failures throw so the bus retries, then parks the message in the error queue.

internal sealed class ApplicationSubmittedConsumer(ICommandHandler<StartApplicationWorkflowCommand, string> handler) : IIntegrationEventHandler<ApplicationSubmitted>
{
    public async Task HandleAsync(ApplicationSubmitted received, CancellationToken cancellationToken) =>
        (await handler.Handle(new StartApplicationWorkflowCommand(received), cancellationToken)).ThrowIfFailed();
}

internal sealed class PaymentCompletedConsumer(ICommandHandler<SignalPaymentCompletedCommand, Unit> handler) : IIntegrationEventHandler<PaymentCompleted>
{
    public async Task HandleAsync(PaymentCompleted received, CancellationToken cancellationToken) =>
        (await handler.Handle(new SignalPaymentCompletedCommand(received.ApplicationId), cancellationToken)).ThrowIfFailed();
}

internal sealed class ApplicationResubmittedConsumer(ICommandHandler<SignalResubmittedCommand, Unit> handler) : IIntegrationEventHandler<ApplicationResubmitted>
{
    public async Task HandleAsync(ApplicationResubmitted received, CancellationToken cancellationToken) =>
        (await handler.Handle(new SignalResubmittedCommand(received.ApplicationId, received.Data), cancellationToken)).ThrowIfFailed();
}

internal sealed class ApplicationCancelledConsumer(ICommandHandler<CancelApplicationWorkflowCommand, Unit> handler) : IIntegrationEventHandler<ApplicationCancelled>
{
    public async Task HandleAsync(ApplicationCancelled received, CancellationToken cancellationToken) =>
        (await handler.Handle(new CancelApplicationWorkflowCommand(received.ApplicationId), cancellationToken)).ThrowIfFailed();
}

/// <summary>Our own event: the task was committed as completed → resume the workflow waiting on it.</summary>
internal sealed class HumanTaskCompletedConsumer(ICommandHandler<ResumeHumanTaskCommand, Unit> handler) : IIntegrationEventHandler<HumanTaskCompleted>
{
    public async Task HandleAsync(HumanTaskCompleted received, CancellationToken cancellationToken) =>
        (await handler.Handle(new ResumeHumanTaskCommand(received.TaskId), cancellationToken)).ThrowIfFailed();
}

internal static class ResultExtensions
{
    public static void ThrowIfFailed(this Result result)
    {
        if (result.IsFailure)
        {
            throw new InvalidOperationException($"{result.Error.Code}: {result.Error.Description}");
        }
    }
}
