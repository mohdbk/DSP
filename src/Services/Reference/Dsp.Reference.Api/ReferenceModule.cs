using Dsp.Platform.Infrastructure.Persistence;
using Dsp.Platform.Web.Endpoints;
using Dsp.Reference.Application;
using Dsp.Reference.Infrastructure;
using Dsp.Reference.Infrastructure.Persistence;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Dsp.Reference.Api;

/// <summary>
/// The Reference module: lists of values reused by forms, entity types and services (legal forms, sectors, emirates…),
/// managed in the back office. Hosted in the Platform host; can run alone via Program.cs.
/// </summary>
public static class ReferenceModule
{
    public const string Name = "reference";

    public static IHostApplicationBuilder AddReferenceModule(this IHostApplicationBuilder builder)
    {
        builder.Services.AddReferenceApplication();
        builder.AddReferenceInfrastructure();
        builder.Services.AddEndpointModules(typeof(ReferenceModule).Assembly);
        return builder;
    }

    public static async Task StartReferenceModuleAsync(this WebApplication app)
    {
        if (app.Environment.IsDevelopment())
        {
            await app.MigrateDatabaseAsync<ReferenceDbContext>(ReferenceSeeder.SeedAsync);
        }
    }
}
