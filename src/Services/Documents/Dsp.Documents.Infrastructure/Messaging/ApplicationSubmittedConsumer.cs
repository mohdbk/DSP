using Dsp.Contracts.Applications;
using Dsp.Documents.Application.Documents;
using Dsp.Platform.Application.Messaging;

namespace Dsp.Documents.Infrastructure.Messaging;

internal sealed class ApplicationSubmittedConsumer(ICommandHandler<RecordApplicationOwnerCommand, Unit> handler) : IIntegrationEventHandler<ApplicationSubmitted>
{
    public Task HandleAsync(ApplicationSubmitted received, CancellationToken cancellationToken) =>
        handler.Handle(new RecordApplicationOwnerCommand(received.ApplicationId, received.Applicant.UserId, received.OnBehalfOf?.OrganizationId, received.ServiceCode), cancellationToken);
}
