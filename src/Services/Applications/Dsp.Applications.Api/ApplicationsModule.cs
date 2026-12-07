using Dsp.Applications.Application;
using Dsp.Applications.Infrastructure.Persistence;
using Dsp.Applications.Infrastructure;
using Dsp.Platform.Infrastructure.Persistence;
using Dsp.Platform.Web.Endpoints;
using Dsp.Platform.Web;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Dsp.Applications.Api;

/// <summary>
/// The Applications module: registration (<see cref="AddApplicationsModule"/>) and startup work (<see cref="StartApplicationsModuleAsync"/>).
/// A host composes any set of modules into one application (modular monolith); the module's code, database schema and
/// outbox stay its own, so it can also run as its own service (Program.cs) without changes.
/// </summary>
public static class ApplicationsModule
{
    public const string Name = "applications";

    public static IHostApplicationBuilder AddApplicationsModule(this IHostApplicationBuilder builder)
    {
        builder.Services.AddApplicationsApplication();
        builder.AddApplicationsInfrastructure();
        builder.Services.AddEndpointModules(typeof(ApplicationsModule).Assembly);
        return builder;
    }

    /// <summary>Migrations and seed data (Development) and other startup work; call after the application is built.</summary>
    public static async Task StartApplicationsModuleAsync(this WebApplication app)
    {
        if (app.Environment.IsDevelopment())
        {
            await app.MigrateDatabaseAsync<ApplicationsDbContext>();
        }
    }
}
