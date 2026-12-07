using System.Collections.Concurrent;
using Dsp.Platform.Domain;
using Microsoft.Extensions.DependencyInjection;

namespace Dsp.Platform.Application.Messaging;

public interface IDomainEventDispatcher
{
    Task DispatchAsync(IEnumerable<IDomainEvent> domainEvents, CancellationToken cancellationToken);
}

/// <summary>Resolves handlers lazily from the current scope, so handlers may depend on the DbContext without a cycle.</summary>
public sealed class DomainEventDispatcher(IServiceProvider serviceProvider) : IDomainEventDispatcher
{
    private static readonly ConcurrentDictionary<Type, Type> HandlerTypes = new();

    public async Task DispatchAsync(IEnumerable<IDomainEvent> domainEvents, CancellationToken cancellationToken)
    {
        foreach (var domainEvent in domainEvents)
        {
            var handlerType = HandlerTypes.GetOrAdd(
                domainEvent.GetType(),
                t => typeof(IDomainEventHandler<>).MakeGenericType(t));

            foreach (var handler in serviceProvider.GetServices(handlerType))
            {
                var method = handlerType.GetMethod(nameof(IDomainEventHandler<IDomainEvent>.Handle))!;
                await ((Task)method.Invoke(handler, [domainEvent, cancellationToken])!).ConfigureAwait(false);
            }
        }
    }
}
