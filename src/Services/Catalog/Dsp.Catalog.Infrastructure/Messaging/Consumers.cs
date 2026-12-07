using Dsp.Catalog.Application.Workflows;
using Dsp.Contracts.Workflow;
using Dsp.Platform.Application.Messaging;

namespace Dsp.Catalog.Infrastructure.Messaging;

/// <summary>Keeps the Catalog's list of usable workflows in step with the Service Studio.</summary>
internal sealed class ProcessPublishedConsumer(ICommandHandler<ApplyProcessPublishedCommand, Unit> handler) : IIntegrationEventHandler<ProcessPublished>
{
    public Task HandleAsync(ProcessPublished received, CancellationToken cancellationToken)
    {
        var m = received;
        return handler.Handle(new ApplyProcessPublishedCommand(m.ProcessId, m.Name, m.Version, m.PublishedAt), cancellationToken);
    }
}

internal sealed class ProcessDeactivatedConsumer(ICommandHandler<ApplyProcessDeactivatedCommand, Unit> handler) : IIntegrationEventHandler<ProcessDeactivated>
{
    public Task HandleAsync(ProcessDeactivated received, CancellationToken cancellationToken) =>
        handler.Handle(new ApplyProcessDeactivatedCommand(received.ProcessId, received.DeactivatedAt), cancellationToken);
}
