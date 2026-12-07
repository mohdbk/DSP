using System.Reflection;
using Dsp.Platform.Application.Abstractions;
using Dsp.Platform.Domain.Localization;
using Dsp.Workflow.Application.Abstractions;
using Dsp.Workflow.Domain.Processes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Dsp.Workflow.Infrastructure.Persistence;

/// <summary>
/// Creates and publishes the platform's default Studio processes (embedded <c>Seed/*.process.json</c>, e.g. the entity
/// registration review) when they do not exist yet. Never touches a process that exists — administrators own it from
/// then on. Runs after start-up (the engine must be ready to deploy) and retries a few times.
/// </summary>
internal sealed class ProcessSeeder(IServiceScopeFactory scopes, LanguageSettings languages, IHostEnvironment environment, ILogger<ProcessSeeder> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        for (var attempt = 1; attempt <= 6 && !stoppingToken.IsCancellationRequested; attempt++)
        {
            try
            {
                await SeedAsync(stoppingToken);
                return;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Seeding default processes failed (attempt {Attempt})", attempt);
                await Task.Delay(TimeSpan.FromSeconds(5 * attempt), stoppingToken);
            }
        }
    }

    private async Task SeedAsync(CancellationToken ct)
    {
        if (environment.IsDevelopment())
        {
            // The development stand-in for the licensing system (the registry's mock endpoints).
            await using var scope = scopes.CreateAsyncScope();
            var connectors = scope.ServiceProvider.GetRequiredService<IRestConnectorRepository>();
            if (await connectors.GetAsync("licensing-dev", ct) is null)
            {
                connectors.Add(Dsp.Workflow.Domain.Connectors.RestConnector.Create("licensing-dev",
                    LocalizedText.Of(("en", "Licensing system (development)"), ("ar", "نظام الترخيص (تطوير)")),
                    "https+http://registry/api/registry/dev/mock-licensing", null, 10, "seed", DateTimeOffset.UtcNow).Value);
                await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(ct);
            }
        }

        var assembly = Assembly.GetExecutingAssembly();
        foreach (var name in assembly.GetManifestResourceNames().Where(n => n.EndsWith(".process.json", StringComparison.Ordinal)))
        {
            await using var stream = assembly.GetManifestResourceStream(name)!;
            using var reader = new StreamReader(stream);
            var definition = ProcessJson.Deserialize(await reader.ReadToEndAsync(ct));

            await using var scope = scopes.CreateAsyncScope();
            var processes = scope.ServiceProvider.GetRequiredService<IProcessRepository>();
            if (await processes.ExistsAsync(definition.Id, ct))
            {
                continue;
            }

            var now = DateTimeOffset.UtcNow;
            var process = WorkflowProcess.Create(definition, "seed", now);
            if (process.IsFailure)
            {
                throw new InvalidOperationException($"Seed process {definition.Id} is invalid: {process.Error.Description}");
            }

            var draft = process.Value.PrepareToPublish(languages.RequiredCodes);
            if (draft.IsFailure)
            {
                throw new InvalidOperationException($"Seed process {definition.Id} cannot be published: {draft.Error.Description}");
            }

            var deployment = await scope.ServiceProvider.GetRequiredService<IProcessDeployer>().DeployAsync(draft.Value.Definition, ct);
            process.Value.Publish(deployment.EngineVersion, "seed", now);
            processes.Add(process.Value);
            await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(ct);
            logger.LogInformation("Seeded and published process {ProcessId}", definition.Id);
        }
    }
}
