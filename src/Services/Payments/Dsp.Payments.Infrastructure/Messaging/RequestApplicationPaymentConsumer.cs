using Dsp.Contracts.Workflow;
using Dsp.Payments.Application.Payments;
using Dsp.Platform.Application.Messaging;

namespace Dsp.Payments.Infrastructure.Messaging;

/// <summary>The workflow's "Request payment" activity asks for the fee to be collected.</summary>
internal sealed class RequestApplicationPaymentConsumer(ICommandHandler<RequestPaymentCommand, Unit> handler) : IIntegrationEventHandler<RequestApplicationPayment>
{
    public async Task HandleAsync(RequestApplicationPayment received, CancellationToken cancellationToken)
    {
        var m = received;
        var result = await handler.Handle(new RequestPaymentCommand(m.ApplicationId, m.ReferenceNumber, m.PayerId, m.Amount, m.Currency, m.OrganizationId, m.ServiceCode), cancellationToken);
        if (result.IsFailure)
        {
            throw new InvalidOperationException(result.Error.Description);
        }
    }
}
