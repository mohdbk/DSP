using Dsp.Documents.Application;
using Dsp.Documents.Infrastructure.Persistence;
using Dsp.Documents.Infrastructure;
using Dsp.Platform.Infrastructure.Persistence;
using Dsp.Platform.Web.Endpoints;
using Dsp.Platform.Web;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Dsp.Documents.Api;

/// <summary>
/// The Documents module: registration (<see cref="AddDocumentsModule"/>) and startup work (<see cref="StartDocumentsModuleAsync"/>).
/// A host composes any set of modules into one application (modular monolith); the module's code, database schema and
/// outbox stay its own, so it can also run as its own service (Program.cs) without changes.
/// </summary>
public static class DocumentsModule
{
    public const string Name = "documents";

    public static IHostApplicationBuilder AddDocumentsModule(this IHostApplicationBuilder builder)
    {
        builder.Services.AddDocumentsApplication();
        builder.AddDocumentsInfrastructure();
        builder.Services.AddEndpointModules(typeof(DocumentsModule).Assembly);
        return builder;
    }

    /// <summary>Migrations and seed data (Development) and other startup work; call after the application is built.</summary>
    public static async Task StartDocumentsModuleAsync(this WebApplication app)
    {
        if (app.Environment.IsDevelopment())
        {
            await app.MigrateDatabaseAsync<DocumentsDbContext>();
        }
    }
}
