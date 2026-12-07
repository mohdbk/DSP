using Dsp.Platform.Application;
using Microsoft.Extensions.DependencyInjection;

namespace Dsp.Localization.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddLocalizationApplication(this IServiceCollection services) =>
        services.AddApplicationHandlers(typeof(DependencyInjection).Assembly);
}
