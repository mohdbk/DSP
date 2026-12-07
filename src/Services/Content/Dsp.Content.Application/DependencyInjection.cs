using Dsp.Content.Application.Slides;
using Dsp.Platform.Application;
using Microsoft.Extensions.DependencyInjection;

namespace Dsp.Content.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddContentApplication(this IServiceCollection services)
    {
        services.AddScoped<SlideInputMapper>();
        return services.AddApplicationHandlers(typeof(DependencyInjection).Assembly);
    }
}
