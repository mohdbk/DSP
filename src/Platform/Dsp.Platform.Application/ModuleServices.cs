using System.Collections.Concurrent;
using System.Reflection;
using Dsp.Platform.Application.Abstractions;
using Microsoft.Extensions.DependencyInjection;

namespace Dsp.Platform.Application;

/// <summary>
/// Modular monolith support. Several modules (Catalog, Applications…) share one dependency container in a host process,
/// but each module has its own database (unit of work) and its own outbox (event bus). Those two ports are registered per
/// module as keyed services (key = module name), and module services receive their own module's instances:
/// <see cref="Create"/> supplies them by constructor type, everything else comes from the container as usual.
/// </summary>
public static class ModuleServices
{
    private static readonly ConcurrentDictionary<Type, (ObjectFactory Factory, Type[] Ports)> Factories = new();

    /// <summary>Module key of a type, from its assembly name by convention: "Dsp.Catalog.Application" → "catalog".</summary>
    public static string KeyFor(Type type) => KeyFor(type.Assembly);

    public static string KeyFor(Assembly assembly)
    {
        var parts = (assembly.GetName().Name ?? string.Empty).Split('.');
        return parts.Length >= 2 && parts[0] == "Dsp" ? parts[1].ToLowerInvariant() : string.Empty;
    }

    /// <summary>Creates <paramref name="implementation"/>, injecting its module's <see cref="IUnitOfWork"/> and <see cref="IEventBus"/>.</summary>
    public static object Create(IServiceProvider services, Type implementation)
    {
        var (factory, ports) = Factories.GetOrAdd(implementation, static type =>
        {
            var constructor = type.GetConstructors().OrderByDescending(c => c.GetParameters().Length).First();
            var ports = constructor.GetParameters()
                .Select(p => p.ParameterType)
                .Where(t => t == typeof(IUnitOfWork) || t == typeof(IEventBus))
                .Distinct()
                .ToArray();
            return (ActivatorUtilities.CreateFactory(type, ports), ports);
        });

        var key = KeyFor(implementation);
        var arguments = ports.Select(port => Resolve(services, port, key)).ToArray();
        return factory(services, arguments);
    }

    private static object Resolve(IServiceProvider services, Type port, string key) =>
        // Keyed registration first (always present for modules); the unkeyed one covers tests and single-module hosts.
        (services as IKeyedServiceProvider)?.GetKeyedService(port, key)
        ?? services.GetService(port)
        ?? throw new InvalidOperationException($"No {port.Name} is registered for module '{key}'.");

    /// <summary>Registers <typeparamref name="T"/> as a scoped module service (see <see cref="Create"/>).</summary>
    public static IServiceCollection AddModuleScoped<T>(this IServiceCollection services)
        where T : class =>
        services.AddScoped(sp => (T)Create(sp, typeof(T)));

    /// <summary>
    /// For hosts that run several modules: makes an unkeyed <see cref="IUnitOfWork"/> / <see cref="IEventBus"/> request fail
    /// loudly instead of silently returning another module's database.
    /// </summary>
    public static IServiceCollection ForbidUnkeyedModulePorts(this IServiceCollection services)
    {
        foreach (var port in new[] { typeof(IUnitOfWork), typeof(IEventBus) })
        {
            foreach (var descriptor in services.Where(d => d.ServiceType == port && !d.IsKeyedService).ToList())
            {
                services.Remove(descriptor);
            }

            services.AddScoped(port, _ => throw new InvalidOperationException(
                $"This host runs several modules: {port.Name} must be resolved per module (see ModuleServices), not directly."));
        }

        return services;
    }
}
