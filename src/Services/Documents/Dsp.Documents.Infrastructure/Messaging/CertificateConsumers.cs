using Dsp.Contracts.Documents;
using Dsp.Contracts.Registry;
using Dsp.Documents.Application.Certificates;
using Dsp.Platform.Application.Messaging;

namespace Dsp.Documents.Infrastructure.Messaging;

internal sealed class IssueCertificateConsumer(ICommandHandler<IssueCertificateCommand, Unit> handler) : IIntegrationEventHandler<IssueCertificate>
{
    public async Task HandleAsync(IssueCertificate received, CancellationToken cancellationToken)
    {
        var result = await handler.Handle(new IssueCertificateCommand(received), cancellationToken);
        if (result.IsFailure)
        {
            throw new InvalidOperationException($"Certificate {received.CommandId} was not issued: {result.Error.Description}");
        }
    }
}

internal sealed class RegistryItemChangedConsumer(ICommandHandler<ApplyRecordChangeCommand, Unit> handler) : IIntegrationEventHandler<RegistryItemChanged>
{
    public Task HandleAsync(RegistryItemChanged received, CancellationToken cancellationToken) =>
        handler.Handle(new ApplyRecordChangeCommand(received.ItemId, received.Action, received.Status, received.ChangedAt), cancellationToken);
}
