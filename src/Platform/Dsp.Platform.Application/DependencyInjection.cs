using System.Reflection;
using Dsp.Platform.Application.Audit;
using Dsp.Platform.Application.Messaging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Dsp.Platform.Application;

public static class DependencyInjection
{
    private static readonly Type[] HandlerInterfaces =
    [
        typeof(ICommandHandler<,>),
        typeof(IQueryHandler<,>),
        typeof(IDomainEventHandler<>),
    ];

    /// <summary>Registers every command, query and domain-event handler found in <paramref name="assembly"/>.</summary>
    public static IServiceCollection AddApplicationHandlers(this IServiceCollection services, Assembly assembly)
    {
        services.TryAddScoped<IDomainEventDispatcher, DomainEventDispatcher>();
        services.TryAddScoped<IAuditContext, AuditContext>();
        services.TryAddSingleton(TimeProvider.System);

        var registrations = assembly.GetTypes()
            .Where(t => t is { IsAbstract: false, IsInterface: false })
            .SelectMany(t => t.GetInterfaces()
                .Where(i => i.IsGenericType && HandlerInterfaces.Contains(i.GetGenericTypeDefinition()))
                .Select(i => (Service: i, Implementation: t)));

        foreach (var (service, implementation) in registrations)
        {
            // Each handler gets its own module's unit of work and event bus (several modules can share one container).
            // Command handlers are wrapped so the audit log knows which use case made a change.
            if (service.GetGenericTypeDefinition() == typeof(ICommandHandler<,>))
            {
                var auditing = typeof(AuditingCommandHandler<,>).MakeGenericType(service.GetGenericArguments());
                services.AddScoped(service, sp => Activator.CreateInstance(auditing, ModuleServices.Create(sp, implementation), sp.GetRequiredService<IAuditContext>())!);
            }
            else
            {
                services.AddScoped(service, sp => ModuleServices.Create(sp, implementation));
            }
        }

        return services;
    }
}
