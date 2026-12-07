using Dsp.Applications.Application.Applications;
using Dsp.Platform.Application;
using Microsoft.Extensions.DependencyInjection;

namespace Dsp.Applications.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplicationsApplication(this IServiceCollection services) =>
        services.AddApplicationHandlers(typeof(DependencyInjection).Assembly).AddScoped<CitizenAccess>();
}
