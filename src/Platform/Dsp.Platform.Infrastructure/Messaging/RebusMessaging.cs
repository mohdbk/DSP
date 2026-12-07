using Dsp.Contracts.Access;
using Dsp.Platform.Application.Abstractions;
using Dsp.Platform.Application.Messaging;
using Dsp.Platform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Rebus.Activation;
using Rebus.Bus;
using Rebus.Config;
using Rebus.Handlers;
using Rebus.Logging;
using Rebus.Messages;
using Rebus.Pipeline;
using Rebus.Retry.Simple;
using Rebus.Transport;
using RebusLogLevel = Rebus.Logging.LogLevel;

namespace Dsp.Platform.Infrastructure.Messaging;

/// <summary>A message the platform has already handled for a given handler (de-duplication of redeliveries).</summary>
public sealed class InboxRecord
{
    private InboxRecord() { } // EF Core

    public InboxRecord(string messageId, string handler, DateTimeOffset processedAt) =>
        (MessageId, Handler, ProcessedAt) = (messageId, handler, processedAt);

    public string MessageId { get; private set; } = null!;
    public string Handler { get; private set; } = null!;
    public DateTimeOffset ProcessedAt { get; private set; }
}

/// <summary>Publishes to the bus; used by the outbox dispatchers.</summary>
internal interface IMessagePublisher
{
    Task PublishAsync(object message, string messageId, CancellationToken cancellationToken);
}

/// <summary>
/// The host's connection to RabbitMQ (Rebus): a one-way client for publishing, one bus per module (queue = module name,
/// subscribed to every message type its handlers accept) and a per-instance auto-delete queue for <see cref="AccessChanged"/>.
/// </summary>
internal sealed class RebusBusHost(
    IServiceProvider services,
    MessagingRegistry registry,
    string connectionString,
    string instanceName,
    ILoggerFactory loggerFactory) : IHostedService, IMessagePublisher, IAsyncDisposable
{
    private readonly TaskCompletionSource _ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly List<IBus> _buses = [];
    private IBus? _publisher;

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        var logging = new RebusLoggerFactory(loggerFactory);

        _publisher = Configure.OneWayClient()
            .Logging(l => l.Use(logging))
            .Transport(t => t.UseRabbitMqAsOneWayClient(connectionString))
            .Start();

        foreach (var module in registry.Modules.Where(m => m.MessageTypes.Count > 0))
        {
            var bus = Configure.With(new ModuleHandlerActivator(services, module))
                .Logging(l => l.Use(logging))
                .Transport(t => t.UseRabbitMq(connectionString, module.Name))
                .Options(o => o.RetryStrategy(errorQueueName: $"{module.Name}-error", maxDeliveryAttempts: 5))
                .Start();
            _buses.Add(bus);
            foreach (var type in module.MessageTypes)
            {
                await bus.Subscribe(type);
            }
        }

        // Every instance clears its own permission cache: its own queue (fan-out), removed by RabbitMQ when the instance
        // disconnects (auto-delete). Durable, because RabbitMQ 4 rejects transient non-exclusive queues.
        var accessBus = Configure.With(new AccessChangedActivator(services))
            .Logging(l => l.Use(logging))
            .Transport(t => t.UseRabbitMq(connectionString, $"{instanceName}-access-changed-{Guid.NewGuid():N}")
                .InputQueueOptions(q => q.SetAutoDelete(true).SetDurable(true)))
            .Start();
        _buses.Add(accessBus);
        await accessBus.Subscribe<AccessChanged>();

        _ready.TrySetResult();
    }

    public async Task PublishAsync(object message, string messageId, CancellationToken cancellationToken)
    {
        await _ready.Task.WaitAsync(cancellationToken);
        await _publisher!.Publish(message, new Dictionary<string, string> { [Headers.MessageId] = messageId });
    }

    public Task StopAsync(CancellationToken cancellationToken) => DisposeAsync().AsTask();

    public ValueTask DisposeAsync()
    {
        foreach (var bus in _buses)
        {
            bus.Dispose();
        }

        _buses.Clear();
        _publisher?.Dispose();
        _publisher = null;
        return ValueTask.CompletedTask;
    }
}

/// <summary>Resolves a module's <see cref="IIntegrationEventHandler{TMessage}"/>s for a message, each wrapped in the inbox.</summary>
internal sealed class ModuleHandlerActivator(IServiceProvider services, MessagingModule module) : IHandlerActivator
{
    public Task<IEnumerable<IHandleMessages<TMessage>>> GetHandlers<TMessage>(TMessage message, ITransactionContext transactionContext) =>
        Task.FromResult<IEnumerable<IHandleMessages<TMessage>>>(
            [.. module.HandlersFor(typeof(TMessage)).Select(type => new InboxHandler<TMessage>(services, module, type))]);
}

/// <summary>
/// Runs one module handler for one message, exactly once per message id: the inbox record is added to the module's
/// DbContext and committed with whatever the handler saves (or right after it, if it saves nothing).
/// </summary>
internal sealed class InboxHandler<TMessage>(IServiceProvider services, MessagingModule module, Type handlerType) : IHandleMessages<TMessage>
{
    public async Task Handle(TMessage message)
    {
        var messageId = MessageContext.Current?.Headers.GetValueOrDefault(Headers.MessageId) ?? Guid.NewGuid().ToString();
        var handlerName = handlerType.FullName!;

        await using var scope = services.CreateAsyncScope();
        var db = (DspDbContext)scope.ServiceProvider.GetRequiredService(module.ContextType);
        if (await db.Set<InboxRecord>().AsNoTracking().AnyAsync(r => r.MessageId == messageId && r.Handler == handlerName))
        {
            return; // already handled (redelivery)
        }

        db.Set<InboxRecord>().Add(new InboxRecord(messageId, handlerName, DateTimeOffset.UtcNow));
        var handler = (IIntegrationEventHandler<TMessage>)ActivatorUtilities.CreateInstance(scope.ServiceProvider, handlerType);
        await handler.HandleAsync(message, CancellationToken.None);

        if (db.ChangeTracker.Entries<InboxRecord>().Any(e => e.State == EntityState.Added))
        {
            try
            {
                await db.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                if (!await db.Set<InboxRecord>().AsNoTracking().AnyAsync(r => r.MessageId == messageId && r.Handler == handlerName))
                {
                    throw;
                }

                // another instance handled the same delivery concurrently
            }
        }
    }
}

/// <summary>Clears this instance's cached permissions (see <see cref="IAccessCache"/>) when access changes.</summary>
internal sealed class AccessChangedActivator(IServiceProvider services) : IHandlerActivator
{
    public Task<IEnumerable<IHandleMessages<TMessage>>> GetHandlers<TMessage>(TMessage message, ITransactionContext transactionContext) =>
        Task.FromResult<IEnumerable<IHandleMessages<TMessage>>>(
            message is AccessChanged ? [(IHandleMessages<TMessage>)(object)new AccessChangedHandler(services)] : []);

    private sealed class AccessChangedHandler(IServiceProvider services) : IHandleMessages<AccessChanged>
    {
        public Task Handle(AccessChanged message) =>
            services.GetService<IAccessCache>()?.InvalidateAllAsync() ?? Task.CompletedTask;
    }
}

/// <summary>Sends Rebus logs to Microsoft.Extensions.Logging.</summary>
internal sealed class RebusLoggerFactory(ILoggerFactory factory) : IRebusLoggerFactory
{
    public ILog GetLogger<T>() => GetLogger(typeof(T));

    public ILog GetLogger(Type type) => new Log(factory.CreateLogger("Rebus." + type.Name));

    private sealed class Log(ILogger logger) : ILog
    {
        public void Debug(string message, params object[] objs) => logger.LogDebug(message, objs);
        public void Info(string message, params object[] objs) => logger.LogInformation(message, objs);
        public void Warn(string message, params object[] objs) => logger.LogWarning(message, objs);
        public void Warn(Exception exception, string message, params object[] objs) => logger.LogWarning(exception, message, objs);
        public void Error(string message, params object[] objs) => logger.LogError(message, objs);
        public void Error(Exception exception, string message, params object[] objs) => logger.LogError(exception, message, objs);
    }
}

/// <summary>The modules registered for messaging in this host.</summary>
internal sealed class MessagingRegistry
{
    public List<MessagingModule> Modules { get; } = [];
}

/// <summary>A module's messaging: its DbContext (outbox + inbox) and its integration-event handlers.</summary>
internal sealed record MessagingModule(string Name, Type ContextType, IReadOnlyList<Type> Handlers)
{
    public IReadOnlyList<Type> MessageTypes { get; } = [.. Handlers.SelectMany(MessagesOf).Distinct()];

    public IEnumerable<Type> HandlersFor(Type message) => Handlers.Where(h => MessagesOf(h).Contains(message));

    public static IEnumerable<Type> MessagesOf(Type handler) => handler.GetInterfaces()
        .Where(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IIntegrationEventHandler<>))
        .Select(i => i.GetGenericArguments()[0]);
}
