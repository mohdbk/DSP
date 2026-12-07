using Dsp.Platform.Application;
using Microsoft.Extensions.DependencyInjection;

namespace Dsp.Notifications.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddNotificationsApplication(this IServiceCollection services)
    {
        services.AddScoped<Notifications.NotificationTypeResolver>();
        services.AddModuleScoped<Notifications.NotificationTypeSeeder>();
        return services.AddApplicationHandlers(typeof(DependencyInjection).Assembly);
    }
}
