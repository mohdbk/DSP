using Dsp.Platform.Application.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Dsp.Platform.Infrastructure.Persistence;

public static class DatabaseExtensions
{
    /// <summary>
    /// Registers the service's own SQL Server database (database-per-service).
    /// <paramref name="connectionName"/> matches the Aspire resource name, e.g. "applications-db".
    /// </summary>
    /// <summary>Module schema by convention: the connection name without "-db" (e.g. "catalog-db" → "catalog").</summary>
    public static string SchemaFor(string connectionName) =>
        connectionName.EndsWith("-db", StringComparison.Ordinal) ? connectionName[..^3] : connectionName;

    public static IHostApplicationBuilder AddDspSqlServer<TContext>(this IHostApplicationBuilder builder, string connectionName)
        where TContext : DspDbContext
    {
        var connectionString = builder.Configuration.GetConnectionString(connectionName)
            ?? throw new InvalidOperationException($"Connection string '{connectionName}' is not configured.");

        Microsoft.Extensions.DependencyInjection.Extensions.ServiceCollectionDescriptorExtensions.TryAddSingleton<Dsp.Platform.Application.Lists.IListExecutor, Lists.ListExecutor>(builder.Services);
        var module = SchemaFor(connectionName);
        builder.Services.AddDbContext<TContext>((services, options) => options
            .UseSqlServer(
                connectionString,
                sql => sql
                    .MigrationsAssembly(typeof(TContext).Assembly.FullName)
                    // Each module keeps its migration history in its own schema ("catalog-db" -> catalog.__EFMigrationsHistory),
                    // so several modules can share one database without seeing each other's migrations.
                    .MigrationsHistoryTable("__EFMigrationsHistory", module))
            // Every saved change is described in the audit log, in the same transaction (services: the request's scope).
            .AddInterceptors(new AuditInterceptor(services, module)));

        // Adds health check, retries on transient faults, tracing and metrics.
        builder.EnrichSqlServerDbContext<TContext>();

        // Per module (keyed by schema, e.g. "catalog"), so modules sharing a host each get their own; plus the unkeyed
        // registration for single-module hosts (multi-module hosts forbid it, see ModuleServices.ForbidUnkeyedModulePorts).
        builder.Services.AddKeyedScoped<IUnitOfWork>(SchemaFor(connectionName), (sp, _) => sp.GetRequiredService<TContext>());
        builder.Services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<TContext>());
        return builder;
    }

    /// <summary>Applies pending EF Core migrations. Intended for development; production runs migration bundles in the pipeline.</summary>
    public static async Task MigrateDatabaseAsync<TContext>(this IHost host, Func<TContext, CancellationToken, Task>? seed = null)
        where TContext : DbContext
    {
        await using var scope = host.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<TContext>();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(DatabaseExtensions));

        var strategy = context.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            logger.LogInformation("Applying migrations for {DbContext}", typeof(TContext).Name);
            await context.Database.MigrateAsync();
        });

        if (seed is not null)
        {
            await seed(context, CancellationToken.None);
        }
    }
}
