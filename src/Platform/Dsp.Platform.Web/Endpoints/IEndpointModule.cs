using System.Reflection;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Dsp.Platform.Web.Endpoints;

/// <summary>A group of minimal-API endpoints for one feature/resource.</summary>
public interface IEndpointModule
{
    void MapEndpoints(IEndpointRouteBuilder app);
}

public static class EndpointModuleExtensions
{
    public static IServiceCollection AddEndpointModules(this IServiceCollection services, Assembly assembly)
    {
        var modules = assembly.GetTypes()
            .Where(t => t is { IsAbstract: false, IsInterface: false } && t.IsAssignableTo(typeof(IEndpointModule)))
            .Select(t => ServiceDescriptor.Transient(typeof(IEndpointModule), t));

        services.TryAddEnumerable(modules);
        return services;
    }

    public static WebApplication MapEndpointModules(this WebApplication app)
    {
        foreach (var module in app.Services.GetRequiredService<IEnumerable<IEndpointModule>>())
        {
            module.MapEndpoints(app);
        }

        return app;
    }
}
