using Dsp.Access.Application.Roles;
using Dsp.Platform.Application;
using Microsoft.Extensions.DependencyInjection;

namespace Dsp.Access.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddAccessApplication(this IServiceCollection services)
    {
        services.AddApplicationHandlers(typeof(DependencyInjection).Assembly);
        services.AddScoped<EffectiveAccessService>();
        services.AddModuleScoped<AccessBootstrapper>();
        return services;
    }
}
