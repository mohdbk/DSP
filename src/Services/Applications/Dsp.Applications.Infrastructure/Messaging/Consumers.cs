using Dsp.Applications.Domain.Applications;
using Dsp.Applications.Application.Workflow;
using Dsp.Contracts.Payments;
using Dsp.Contracts.Workflow;
using Dsp.Platform.Application.Messaging;
using Dsp.Platform.Domain;

namespace Dsp.Applications.Infrastructure.Messaging;

// Thin adapters: message → application command. Failures throw so MassTransit retries, then dead-letters (_error queue).

internal static class ResultGuard
{
    public static void ThrowIfFailed(this Result result)
    {
        if (result.IsFailure)
        {
            throw new InvalidOperationException($"{result.Error.Code}: {result.Error.Description}");
        }
    }
}

internal sealed class SetApplicationStatusConsumer(ICommandHandler<SetStatusCommand, Unit> handler) : IIntegrationEventHandler<SetApplicationStatus>
{
    public async Task HandleAsync(SetApplicationStatus message, CancellationToken cancellationToken)
    {
        var m = message;
        var reasons = m.Reasons?.Select(r => new StatusReason(r.Code, Dsp.Platform.Domain.Localization.LocalizedText.From(r.Label))).ToList();
        var label = m.Label is { } l
            ? new StatusLabel(l.Code, Dsp.Platform.Domain.Localization.LocalizedText.From(l.Internal), Dsp.Platform.Domain.Localization.LocalizedText.From(l.External))
            : null;
        (await handler.Handle(new SetStatusCommand(m.ApplicationId, m.Status, m.Note, m.ActorId, reasons, m.CorrectionFields, label), cancellationToken)).ThrowIfFailed();
    }
}

internal sealed class ApplicationWorkflowStartedConsumer(ICommandHandler<AttachWorkflowCommand, Unit> handler) : IIntegrationEventHandler<ApplicationWorkflowStarted>
{
    public async Task HandleAsync(ApplicationWorkflowStarted message, CancellationToken cancellationToken) =>
        (await handler.Handle(new AttachWorkflowCommand(message.ApplicationId, message.WorkflowInstanceId), cancellationToken)).ThrowIfFailed();
}

internal sealed class PaymentRequestedConsumer(ICommandHandler<AttachPaymentCommand, Unit> handler) : IIntegrationEventHandler<PaymentRequested>
{
    public async Task HandleAsync(PaymentRequested message, CancellationToken cancellationToken)
    {
        var m = message;
        (await handler.Handle(new AttachPaymentCommand(m.ApplicationId, m.PaymentId, m.Amount), cancellationToken)).ThrowIfFailed();
    }
}

internal sealed class PaymentCompletedConsumer(ICommandHandler<ConfirmPaymentCommand, Unit> handler) : IIntegrationEventHandler<PaymentCompleted>
{
    public async Task HandleAsync(PaymentCompleted message, CancellationToken cancellationToken)
    {
        var m = message;
        (await handler.Handle(new ConfirmPaymentCommand(m.ApplicationId, m.PaymentId, m.PaidAt), cancellationToken)).ThrowIfFailed();
    }
}
