using Dsp.Localization.Application;
using Dsp.Localization.Domain.Languages;
using Dsp.Localization.Infrastructure.Persistence;
using Dsp.Localization.Infrastructure;
using Dsp.Platform.Application.Abstractions;
using Dsp.Platform.Infrastructure.Persistence;
using Dsp.Platform.Web.Endpoints;
using Dsp.Platform.Web;
using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Dsp.Localization.Api;

/// <summary>
/// The Localization module: registration (<see cref="AddLocalizationModule"/>) and startup work (<see cref="StartLocalizationModuleAsync"/>).
/// A host composes any set of modules into one application (modular monolith); the module's code, database schema and
/// outbox stay its own, so it can also run as its own service (Program.cs) without changes.
/// </summary>
public static class LocalizationModule
{
    public const string Name = "localization";

    public static IHostApplicationBuilder AddLocalizationModule(this IHostApplicationBuilder builder)
    {
        builder.Services.UseLocalLanguageSource(); // this module owns the language data: no HTTP refresh in its host
        builder.Services.AddLocalizationApplication();
        builder.AddLocalizationInfrastructure();
        builder.Services.AddEndpointModules(typeof(LocalizationModule).Assembly);
        return builder;
    }

    /// <summary>Migrations and seed data (Development) and other startup work; call after the application is built.</summary>
    public static async Task StartLocalizationModuleAsync(this WebApplication app)
    {
        if (app.Environment.IsDevelopment())
        {
            await app.MigrateDatabaseAsync<LocalizationDbContext>(LocalizationSeeder.SeedAsync);
        }

        // Load the language set from the database so this host's own validation uses it.
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<LocalizationDbContext>();
        var languages = await db.Languages.AsNoTracking().ToListAsync();
        if (languages.Count > 0)
        {
            app.Services.GetRequiredService<ILanguageCatalog>().Update(LanguageSet.ToSettings(languages));
        }
    }
}
