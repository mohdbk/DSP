using System.Reflection;
using Dsp.Platform.Application.Abstractions;
using Dsp.Platform.Application.Messaging;
using Dsp.Platform.Infrastructure.Persistence;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Dsp.Platform.Infrastructure.Messaging;

/// <summary>
/// Messaging for modules over RabbitMQ (Rebus, MIT). The platform owns delivery guarantees, Rebus only moves messages:
/// <list type="bullet">
/// <item>publishing: the module's transactional outbox (<see cref="OutboxRecord"/>), dispatched with a stable message id;</item>
/// <item>consuming: one queue per module (its own copy of every event), retries then "{module}-error", and the module's
/// inbox (<see cref="InboxRecord"/>) so a redelivered message is handled once.</item>
/// </list>
/// Two steps, so one host can run several modules: <see cref="AddDspMessaging{TContext}"/> per module, then
/// <see cref="AddDspMessagingBus"/> once per host. Module code depends only on <see cref="IEventBus"/> and
/// <see cref="IIntegrationEventHandler{TMessage}"/>, never on the bus library.
/// </summary>
public static class MessagingExtensions
{
    public static IHostApplicationBuilder AddDspMessaging<TContext>(this IHostApplicationBuilder builder, string module, Assembly? handlersAssembly = null)
        where TContext : DspDbContext
    {
        var registry = Registry(builder.Services);
        if (registry.Modules.Any(m => m.Name == module))
        {
            return builder;
        }

        var handlers = handlersAssembly?.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false } && MessagingModule.MessagesOf(t).Any())
            .ToList() ?? [];
        registry.Modules.Add(new MessagingModule(module, typeof(TContext), handlers));

        // Publishing goes through the module's own outbox (committed with its data), then to the bus.
        builder.Services.AddKeyedScoped<IEventBus>(module, (sp, _) => ActivatorUtilities.CreateInstance<OutboxEventBus<TContext>>(sp));
        builder.Services.AddScoped<IEventBus>(sp => ActivatorUtilities.CreateInstance<OutboxEventBus<TContext>>(sp));
        builder.Services.AddHostedService(sp => ActivatorUtilities.CreateInstance<OutboxDispatcher<TContext>>(sp, module));
        return builder;
    }

    /// <summary>Connects this host to RabbitMQ for every module registered with <see cref="AddDspMessaging{TContext}"/>.</summary>
    public static IHostApplicationBuilder AddDspMessagingBus(this IHostApplicationBuilder builder, string connectionName = "messaging")
    {
        var connectionString = builder.Configuration.GetConnectionString(connectionName)
            ?? throw new InvalidOperationException($"Connection string '{connectionName}' is not configured.");
        var registry = Registry(builder.Services);
        var instanceName = builder.Environment.ApplicationName.Replace('.', '-').ToLowerInvariant();

        builder.Services.AddSingleton(sp => new RebusBusHost(sp, registry, connectionString, instanceName, sp.GetRequiredService<ILoggerFactory>()));
        builder.Services.AddSingleton<IMessagePublisher>(sp => sp.GetRequiredService<RebusBusHost>());
        builder.Services.AddHostedService(sp => sp.GetRequiredService<RebusBusHost>());
        return builder;
    }

    private static MessagingRegistry Registry(IServiceCollection services)
    {
        if (services.FirstOrDefault(d => d.ServiceType == typeof(MessagingRegistry))?.ImplementationInstance is MessagingRegistry existing)
        {
            return existing;
        }

        var registry = new MessagingRegistry();
        services.AddSingleton(registry);
        return registry;
    }
}
