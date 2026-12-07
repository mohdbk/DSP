using System.Net.Http.Json;
using Dsp.Notifications.Application.Notifications;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;

namespace Dsp.Notifications.Infrastructure.Channels;

/// <summary>Reads notification templates from the Localization service (namespace "notifications"), cached for a minute.</summary>
internal sealed class LocalizationTemplateSource(HttpClient http, IMemoryCache cache, ILogger<LocalizationTemplateSource> logger) : INotificationTemplateSource
{
    private static readonly IReadOnlyDictionary<string, string> None = new Dictionary<string, string>();

    public async Task<IReadOnlyDictionary<string, string>> GetAsync(string language, CancellationToken cancellationToken)
    {
        if (cache.TryGetValue(language, out IReadOnlyDictionary<string, string>? cached) && cached is not null)
        {
            return cached;
        }

        try
        {
            var templates = await http.GetFromJsonAsync<Dictionary<string, string>>($"/api/localization/resources/notifications/{language}", cancellationToken) ?? [];
            cache.Set(language, (IReadOnlyDictionary<string, string>)templates, TimeSpan.FromMinutes(1));
            return templates;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
        {
            logger.LogWarning("Notification templates for {Language} unavailable ({Message}); using built-in texts", language, ex.Message);
            return None; // not cached: retry on the next notification
        }
    }
}
