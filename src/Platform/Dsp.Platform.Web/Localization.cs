using System.Net.Http.Json;
using Dsp.Platform.Application.Abstractions;
using Dsp.Platform.Domain.Localization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Dsp.Platform.Web;

/// <summary>Holds the latest language snapshot; starts from configuration ("Localization") as a fallback.</summary>
public sealed class LanguageCatalog(LanguageSettings initial) : ILanguageCatalog
{
    private volatile LanguageSettings _current = initial;

    public LanguageSettings Current => _current;

    public void Update(LanguageSettings settings) => _current = settings.Normalize();
}

public static class LocalizationExtensions
{
    public const string ClientName = "localization";

    /// <summary>
    /// Languages come from the Localization service (GET /api/localization/languages), refreshed every minute.
    /// Configuration is only the fallback until the first successful refresh.
    /// </summary>
    internal static IServiceCollection AddDspLanguages(this IServiceCollection services, LanguageSettings fallback)
    {
        services.TryAddSingleton<ILanguageCatalog>(new LanguageCatalog(fallback));
        services.AddTransient(sp => sp.GetRequiredService<ILanguageCatalog>().Current);
        services.AddHttpClient(ClientName, c => c.BaseAddress = new Uri("https+http://localization"));
        services.AddHostedService<LanguageCatalogRefresher>();
        return services;
    }

    /// <summary>
    /// For the Localization service itself (it owns the data): removes the HTTP refresher; the service updates the
    /// catalog from its database at startup and whenever languages change.
    /// </summary>
    public static IServiceCollection UseLocalLanguageSource(this IServiceCollection services)
    {
        var refresher = services.FirstOrDefault(d => d.ImplementationType == typeof(LanguageCatalogRefresher));
        if (refresher is not null)
        {
            services.Remove(refresher);
        }

        return services;
    }
}

internal sealed class LanguageCatalogRefresher(IHttpClientFactory httpClientFactory, ILanguageCatalog catalog, ILogger<LanguageCatalogRefresher> logger)
    : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var dto = await httpClientFactory.CreateClient(LocalizationExtensions.ClientName)
                    .GetFromJsonAsync<LanguagesDto>("/api/localization/languages", stoppingToken);
                if (dto is { Languages.Count: > 0 })
                {
                    catalog.Update(new LanguageSettings
                    {
                        Default = dto.Default,
                        Supported = [.. dto.Languages.Select(l => new Language(l.Code, l.NativeName, l.EnglishName,
                            string.Equals(l.Dir, "rtl", StringComparison.OrdinalIgnoreCase) ? TextDirection.Rtl : TextDirection.Ltr))],
                        Required = [.. dto.Required],
                    });
                }
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
            {
                if (!stoppingToken.IsCancellationRequested)
                {
                    logger.LogWarning("Could not refresh languages from the Localization service ({Message}); keeping the current set", ex.Message);
                }
            }

            await Task.Delay(Interval, stoppingToken).ContinueWith(_ => { }, TaskScheduler.Default);
        }
    }

    private sealed record LanguagesDto(string Default, List<LanguageDto> Languages, List<string> Required);

    private sealed record LanguageDto(string Code, string NativeName, string EnglishName, string Dir);
}
