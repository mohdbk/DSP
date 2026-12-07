using System.Net;
using System.Text.Json;
using Dsp.Registry.Application.Abstractions;
using Microsoft.Extensions.Caching.Memory;

namespace Dsp.Registry.Infrastructure.Catalog;

/// <summary>
/// Service categories from the Catalog module's public API ("https+http://catalog"): a service's category is its topic.
/// Cached for a few minutes (categories rarely change; a stale answer only delays a change by minutes).
/// </summary>
internal sealed class CatalogServiceCategories(HttpClient http, IMemoryCache cache) : IServiceCategories
{
    private static readonly TimeSpan Ttl = TimeSpan.FromMinutes(5);

    public Task<string?> CategoryOfAsync(string serviceCode, CancellationToken cancellationToken) =>
        cache.GetOrCreateAsync($"registry:service-category:{serviceCode.ToUpperInvariant()}", async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = Ttl;
            using var response = await http.GetAsync($"/api/catalog/services/{Uri.EscapeDataString(serviceCode)}", cancellationToken);
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return null;
            }

            response.EnsureSuccessStatusCode();
            using var json = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
            return json.RootElement.TryGetProperty("document", out var document) && document.TryGetProperty("topic", out var topic) ? topic.GetString() : null;
        });

    public async Task<IReadOnlySet<string>> AllAsync(CancellationToken cancellationToken) =>
        await cache.GetOrCreateAsync("registry:service-categories", async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = Ttl;
            using var json = await JsonDocument.ParseAsync(await http.GetStreamAsync("/api/catalog/topics", cancellationToken), cancellationToken: cancellationToken);
            var root = json.RootElement.ValueKind == JsonValueKind.Array ? json.RootElement : json.RootElement.GetProperty("items");
            return (IReadOnlySet<string>)root.EnumerateArray()
                .Select(t => t.TryGetProperty("slug", out var slug) ? slug.GetString() : t.TryGetProperty("id", out var id) ? id.GetString() : null)
                .Where(s => !string.IsNullOrEmpty(s)).Select(s => s!).ToHashSet(StringComparer.OrdinalIgnoreCase);
        }) ?? new HashSet<string>();
}
