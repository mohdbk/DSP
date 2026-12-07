using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Dsp.Platform.Application.Abstractions;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Dsp.Platform.Infrastructure.Validation;

/// <summary>
/// Expands reference-list fields in a JSON Schema before validation: every subschema with "x-dsp-list": "&lt;code&gt;" gets an
/// "enum" of the list's active item codes, so forms reference shared lists instead of copying values. An unknown list
/// allows no value (the form is misconfigured, and that should be visible).
/// </summary>
public static class JsonSchemaLists
{
    public const string Keyword = "x-dsp-list";

    public static async Task<string> ExpandAsync(string schemaJson, IReferenceLists lists, CancellationToken cancellationToken)
    {
        if (!schemaJson.Contains(Keyword, StringComparison.Ordinal))
        {
            return schemaJson;
        }

        var root = JsonNode.Parse(schemaJson)!;
        foreach (var node in Walk(root).OfType<JsonObject>().Where(o => o[Keyword] is JsonValue).ToList())
        {
            var code = node[Keyword]!.GetValue<string>();
            var codes = await lists.ActiveCodesAsync(code, cancellationToken) ?? new HashSet<string>();
            node["enum"] = new JsonArray([.. codes.Order(StringComparer.Ordinal).Select(c => (JsonNode)JsonValue.Create(c)!)]);
        }

        return root.ToJsonString();
    }

    private static IEnumerable<JsonNode> Walk(JsonNode? node)
    {
        if (node is null)
        {
            yield break;
        }

        yield return node;
        var children = node switch
        {
            JsonObject obj => obj.Select(p => p.Value),
            JsonArray arr => arr.AsEnumerable(),
            _ => [],
        };
        foreach (var child in children.SelectMany(Walk))
        {
            yield return child;
        }
    }
}

/// <summary><see cref="IReferenceLists"/> over the Reference module's public API ("https+http://reference"), cached briefly.</summary>
internal sealed class ReferenceListsClient(HttpClient http, IMemoryCache cache) : IReferenceLists
{
    private sealed record ListRow(IReadOnlyList<ItemRow> Items);

    private sealed record ItemRow(string Code, Dictionary<string, string>? Labels);

    public async Task<IReadOnlySet<string>?> ActiveCodesAsync(string listCode, CancellationToken cancellationToken) =>
        (await ActiveItemsAsync(listCode, cancellationToken))?.Select(i => i.Code).ToHashSet(StringComparer.Ordinal);

    public Task<IReadOnlyList<ReferenceListItem>?> ActiveItemsAsync(string listCode, CancellationToken cancellationToken) =>
        cache.GetOrCreateAsync($"dsp:reference-list-items:{listCode}", async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(2);
            using var response = await http.GetAsync($"/api/reference/lists/{Uri.EscapeDataString(listCode)}", cancellationToken);
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return null;
            }

            response.EnsureSuccessStatusCode();
            var list = await response.Content.ReadFromJsonAsync<ListRow>(new JsonSerializerOptions(JsonSerializerDefaults.Web), cancellationToken);
            return (IReadOnlyList<ReferenceListItem>?)(list?.Items.Select(i => new ReferenceListItem(i.Code, i.Labels ?? [])).ToList() ?? []);
        });
}

public static class ReferenceListsExtensions
{
    /// <summary>Registers <see cref="IReferenceLists"/> (idempotent: several modules in one host may call it).</summary>
    public static IHostApplicationBuilder AddReferenceLists(this IHostApplicationBuilder builder)
    {
        if (builder.Services.Any(d => d.ServiceType == typeof(IReferenceLists)))
        {
            return builder;
        }

        builder.Services.AddMemoryCache();
        builder.Services.AddHttpClient<IReferenceLists, ReferenceListsClient>(client =>
            client.BaseAddress = new Uri(builder.Configuration["Services:Reference"] ?? "https+http://reference"));
        return builder;
    }
}
