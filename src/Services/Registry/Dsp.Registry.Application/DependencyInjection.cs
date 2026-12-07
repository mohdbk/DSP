using Dsp.Platform.Application;
using Microsoft.Extensions.DependencyInjection;

namespace Dsp.Registry.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddRegistryApplication(this IServiceCollection services) =>
        services.AddApplicationHandlers(typeof(DependencyInjection).Assembly);
}
