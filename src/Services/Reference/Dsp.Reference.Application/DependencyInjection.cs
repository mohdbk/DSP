using Dsp.Platform.Application;
using Microsoft.Extensions.DependencyInjection;

namespace Dsp.Reference.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddReferenceApplication(this IServiceCollection services) =>
        services.AddApplicationHandlers(typeof(DependencyInjection).Assembly);
}
