using Dsp.Catalog.Application.Services;
using Dsp.Platform.Application;
using Microsoft.Extensions.DependencyInjection;

namespace Dsp.Catalog.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddCatalogApplication(this IServiceCollection services)
    {
        services.AddScoped<DocumentValidator>();
        services.AddScoped<Workflows.WorkflowAvailability>();
        return services.AddApplicationHandlers(typeof(DependencyInjection).Assembly);
    }
}
