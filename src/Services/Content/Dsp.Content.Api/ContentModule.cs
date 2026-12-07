using Dsp.Content.Application.Abstractions;
using Dsp.Content.Application;
using Dsp.Content.Infrastructure.Persistence;
using Dsp.Content.Infrastructure.Storage;
using Dsp.Content.Infrastructure;
using Dsp.Platform.Infrastructure.Persistence;
using Dsp.Platform.Web.Endpoints;
using Dsp.Platform.Web;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Dsp.Content.Api;

/// <summary>
/// The Content module: registration (<see cref="AddContentModule"/>) and startup work (<see cref="StartContentModuleAsync"/>).
/// A host composes any set of modules into one application (modular monolith); the module's code, database schema and
/// outbox stay its own, so it can also run as its own service (Program.cs) without changes.
/// </summary>
public static class ContentModule
{
    public const string Name = "content";

    public static IHostApplicationBuilder AddContentModule(this IHostApplicationBuilder builder)
    {
        builder.Services.AddContentApplication();
        builder.AddContentInfrastructure();
        builder.Services.AddEndpointModules(typeof(ContentModule).Assembly);
        return builder;
    }

    /// <summary>Migrations and seed data (Development) and other startup work; call after the application is built.</summary>
    public static async Task StartContentModuleAsync(this WebApplication app)
    {
        if (app.Environment.IsDevelopment())
        {
            var storage = app.Services.GetRequiredService<IMediaStorage>();
            var options = app.Services.GetRequiredService<ContentOptions>();
            var logger = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger("ContentSeeder");
            await app.MigrateDatabaseAsync<ContentDbContext>((db, ct) =>
                ContentSeeder.SeedAsync(db, storage, options, app.Environment.ContentRootPath, logger, ct));
        }
    }
}
