using Dsp.Payments.Application;
using Dsp.Payments.Infrastructure.Persistence;
using Dsp.Payments.Infrastructure;
using Dsp.Platform.Infrastructure.Persistence;
using Dsp.Platform.Web.Endpoints;
using Dsp.Platform.Web;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Dsp.Payments.Api;

/// <summary>
/// The Payments module: registration (<see cref="AddPaymentsModule"/>) and startup work (<see cref="StartPaymentsModuleAsync"/>).
/// A host composes any set of modules into one application (modular monolith); the module's code, database schema and
/// outbox stay its own, so it can also run as its own service (Program.cs) without changes.
/// </summary>
public static class PaymentsModule
{
    public const string Name = "payments";

    public static IHostApplicationBuilder AddPaymentsModule(this IHostApplicationBuilder builder)
    {
        builder.Services.AddPaymentsApplication();
        builder.AddPaymentsInfrastructure();
        builder.Services.AddEndpointModules(typeof(PaymentsModule).Assembly);
        return builder;
    }

    /// <summary>Migrations and seed data (Development) and other startup work; call after the application is built.</summary>
    public static async Task StartPaymentsModuleAsync(this WebApplication app)
    {
        if (app.Environment.IsDevelopment())
        {
            await app.MigrateDatabaseAsync<PaymentsDbContext>();
        }
    }
}
