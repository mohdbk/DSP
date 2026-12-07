using Dsp.Platform.Infrastructure.Persistence;
using Dsp.Platform.Web.Endpoints;
using Dsp.Registry.Application;
using Dsp.Registry.Infrastructure;
using Dsp.Registry.Infrastructure.Persistence;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Dsp.Registry.Api;

/// <summary>
/// The Registry module: organisations (with representatives and versioned profiles) and registry items (licences,
/// certificates, registrations) with their lifecycle. Hosted in the Delivery host; can run alone via Program.cs.
/// </summary>
public static class RegistryModule
{
    public const string Name = "registry";

    public static IHostApplicationBuilder AddRegistryModule(this IHostApplicationBuilder builder)
    {
        builder.Services.AddRegistryApplication();
        builder.AddRegistryInfrastructure();
        builder.Services.AddEndpointModules(typeof(RegistryModule).Assembly);
        return builder;
    }

    public static async Task StartRegistryModuleAsync(this WebApplication app)
    {
        if (app.Environment.IsDevelopment())
        {
            await app.MigrateDatabaseAsync<RegistryDbContext>(RegistrySeeder.SeedAsync);
        }
    }
}
