using Dsp.Notifications.Application.Notifications;
using Dsp.Notifications.Application;
using Dsp.Notifications.Infrastructure.Persistence;
using Dsp.Notifications.Infrastructure;
using Dsp.Platform.Infrastructure.Persistence;
using Dsp.Platform.Web.Endpoints;
using Dsp.Platform.Web;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Dsp.Notifications.Api;

/// <summary>
/// The Notifications module: registration (<see cref="AddNotificationsModule"/>) and startup work (<see cref="StartNotificationsModuleAsync"/>).
/// A host composes any set of modules into one application (modular monolith); the module's code, database schema and
/// outbox stay its own, so it can also run as its own service (Program.cs) without changes.
/// </summary>
public static class NotificationsModule
{
    public const string Name = "notifications";

    public static IHostApplicationBuilder AddNotificationsModule(this IHostApplicationBuilder builder)
    {
        builder.Services.AddNotificationsApplication();
        builder.AddNotificationsInfrastructure();
        builder.Services.AddEndpointModules(typeof(NotificationsModule).Assembly);
        return builder;
    }

    /// <summary>Migrations and seed data (Development) and other startup work; call after the application is built.</summary>
    public static async Task StartNotificationsModuleAsync(this WebApplication app)
    {
        if (app.Environment.IsDevelopment())
        {
            await app.MigrateDatabaseAsync<NotificationsDbContext>();
            await using var scope = app.Services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<NotificationTypeSeeder>().SeedAsync(CancellationToken.None);
        }
    }
}
