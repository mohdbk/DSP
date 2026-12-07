using Dsp.Catalog.Application;
using Dsp.Catalog.Infrastructure.Persistence;
using Dsp.Catalog.Infrastructure;
using Dsp.Platform.Domain.Localization;
using Dsp.Platform.Infrastructure.Persistence;
using Dsp.Platform.Web.Endpoints;
using Dsp.Platform.Web;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Dsp.Catalog.Api;

/// <summary>
/// The Catalog module: registration (<see cref="AddCatalogModule"/>) and startup work (<see cref="StartCatalogModuleAsync"/>).
/// A host composes any set of modules into one application (modular monolith); the module's code, database schema and
/// outbox stay its own, so it can also run as its own service (Program.cs) without changes.
/// </summary>
public static class CatalogModule
{
    public const string Name = "catalog";

    public static IHostApplicationBuilder AddCatalogModule(this IHostApplicationBuilder builder)
    {
        builder.Services.AddCatalogApplication();
        builder.AddCatalogInfrastructure();
        builder.Services.AddEndpointModules(typeof(CatalogModule).Assembly);
        return builder;
    }

    /// <summary>Migrations and seed data (Development) and other startup work; call after the application is built.</summary>
    public static async Task StartCatalogModuleAsync(this WebApplication app)
    {
        if (app.Environment.IsDevelopment())
        {
            var languages = app.Services.GetRequiredService<LanguageSettings>();
            await app.MigrateDatabaseAsync<CatalogDbContext>((db, ct) => CatalogSeeder.SeedAsync(db, languages, ct));
        }
    }
}
