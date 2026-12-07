using Dsp.Access.Api.Auth;
using Dsp.Access.Application.Roles;
using Dsp.Access.Application;
using Dsp.Access.Infrastructure.Persistence;
using Dsp.Access.Infrastructure;
using Dsp.Platform.Application.Abstractions;
using Dsp.Platform.Infrastructure.Persistence;
using Dsp.Platform.Web.Endpoints;
using Dsp.Platform.Web;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Dsp.Access.Api;

/// <summary>
/// The Access module: registration (<see cref="AddAccessModule"/>) and startup work (<see cref="StartAccessModuleAsync"/>).
/// A host composes any set of modules into one application (modular monolith); the module's code, database schema and
/// outbox stay its own, so it can also run as its own service (Program.cs) without changes.
/// </summary>
public static class AccessModule
{
    public const string Name = "access";

    public static IHostApplicationBuilder AddAccessModule(this IHostApplicationBuilder builder)
    {
        builder.Services.AddAccessApplication();
        builder.AddAccessInfrastructure();

        // The Access module is the source of permissions: resolve them from its own database instead of over HTTP
        // (for every module in the same host).
        builder.Services.AddScoped<ICallerIdentity, ClaimsCallerIdentity>();
        builder.Services.Replace(ServiceDescriptor.Scoped<IAccessResolver, LocalAccessResolver>());
        builder.Services.AddSingleton(builder.Configuration.GetSection(AccessOptions.SectionName).Get<AccessOptions>() ?? new AccessOptions());
        builder.Services.AddEndpointModules(typeof(AccessModule).Assembly);
        return builder;
    }

    /// <summary>Migrations and seed data (Development) and other startup work; call after the application is built.</summary>
    public static async Task StartAccessModuleAsync(this WebApplication app)
    {
        if (app.Environment.IsDevelopment())
        {
            await app.MigrateDatabaseAsync<AccessDbContext>();
        }

        // System roles + bootstrap administrators (runs in every environment; idempotent).
        await using var scope = app.Services.CreateAsyncScope();
        var options = scope.ServiceProvider.GetRequiredService<AccessOptions>();
        await scope.ServiceProvider.GetRequiredService<AccessBootstrapper>().RunAsync(options, CancellationToken.None);
    }
}
