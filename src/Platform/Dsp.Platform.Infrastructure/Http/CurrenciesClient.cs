using System.Net.Http.Json;
using System.Text.Json;
using Dsp.Platform.Application.Abstractions;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Dsp.Platform.Infrastructure.Http;

/// <summary><see cref="ICurrencies"/> over the Localization module's public API ("https+http://localization"), cached briefly.</summary>
internal sealed class CurrenciesClient(HttpClient http, IMemoryCache cache, ILogger<CurrenciesClient> logger) : ICurrencies
{
    private sealed record Row(string Default, IReadOnlyList<CurrencyRow> Currencies);

    private sealed record CurrencyRow(string Code);

    public async Task<CurrencySettings?> GetAsync(CancellationToken cancellationToken)
    {
        if (cache.TryGetValue("dsp:currencies", out CurrencySettings? cached))
        {
            return cached;
        }

        try
        {
            var row = await http.GetFromJsonAsync<Row>("/api/localization/currencies", new JsonSerializerOptions(JsonSerializerDefaults.Web), cancellationToken);
            if (row is null)
            {
                return null;
            }

            var settings = new CurrencySettings(row.Default, row.Currencies.Select(c => c.Code).ToHashSet(StringComparer.Ordinal));
            cache.Set("dsp:currencies", settings, TimeSpan.FromMinutes(2));
            return settings;
        }
        catch (HttpRequestException ex)
        {
            logger.LogWarning(ex, "Currencies could not be read from the Localization module");
            return null;
        }
    }
}

public static class CurrenciesExtensions
{
    /// <summary>Registers <see cref="ICurrencies"/> (idempotent: several modules in one host may call it).</summary>
    public static IHostApplicationBuilder AddCurrencies(this IHostApplicationBuilder builder)
    {
        if (builder.Services.Any(d => d.ServiceType == typeof(ICurrencies)))
        {
            return builder;
        }

        builder.Services.AddMemoryCache();
        builder.Services.AddHttpClient<ICurrencies, CurrenciesClient>(client =>
            client.BaseAddress = new Uri(builder.Configuration["Services:Localization"] ?? "https+http://localization"));
        return builder;
    }
}
