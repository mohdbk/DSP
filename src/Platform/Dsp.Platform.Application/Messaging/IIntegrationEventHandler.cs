namespace Dsp.Platform.Application.Messaging;

/// <summary>
/// Handles an integration event (or command) arriving from another module. Modules implement this in their Infrastructure
/// layer as thin adapters to their use cases; the platform delivers each message once per module (retries, error queue and
/// inbox de-duplication are handled for them), independent of the message-bus library.
/// </summary>
public interface IIntegrationEventHandler<in TMessage>
{
    Task HandleAsync(TMessage message, CancellationToken cancellationToken);
}
