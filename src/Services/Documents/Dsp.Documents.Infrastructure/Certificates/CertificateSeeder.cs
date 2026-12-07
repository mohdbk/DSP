using Dsp.Documents.Application.Certificates;
using Dsp.Documents.Domain.Certificates;
using Dsp.Platform.Domain.Localization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Dsp.Documents.Infrastructure.Certificates;

/// <summary>Development only: a sample bilingual layout to start from (administrators own it once created).</summary>
internal sealed class CertificateSeeder(IServiceScopeFactory scopes, IHostEnvironment environment, ILogger<CertificateSeeder> logger) : BackgroundService
{
    public const string SampleCode = "sample-certificate";


    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!environment.IsDevelopment())
        {
            return;
        }

        for (var attempt = 1; attempt <= 6 && !stoppingToken.IsCancellationRequested; attempt++)
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var templates = scope.ServiceProvider.GetRequiredService<ICertificateTemplateRepository>();
                if (await templates.GetAsync(SampleCode, stoppingToken) is null)
                {
                    templates.Add(CertificateTemplate.Create(SampleCode, LocalizedText.Of(("en", "Certificate"), ("ar", "شهادة")), SampleLayout.Html,
                        PageOrientation.Portrait, "seed", DateTimeOffset.UtcNow).Value);
                    // The host runs several modules, each with its own unit of work: save through this module's context.
                    await scope.ServiceProvider.GetRequiredService<Persistence.DocumentsDbContext>().SaveChangesAsync(stoppingToken);
                }

                return;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Seeding the sample certificate layout failed (attempt {Attempt})", attempt);
                await Task.Delay(TimeSpan.FromSeconds(5 * attempt), stoppingToken);
            }
        }
    }
}
