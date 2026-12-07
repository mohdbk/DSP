using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using Dsp.Platform.Domain.Localization;
using Dsp.Registry.Application.Abstractions;
using Dsp.Registry.Domain.Connectors;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Dsp.Registry.Infrastructure.Connectors;

/// <summary>
/// Calls a lookup connector over HTTP and maps the answer: 404 = not found; anything else that is not a success (or a
/// timeout) = the system is unavailable, so the citizen fills the form in themselves. Header values "{secret:Key:Path}" are
/// read from configuration (secrets never live in the database).
/// </summary>
internal sealed class HttpExternalLookup(IHttpClientFactory httpFactory, IConfiguration configuration, ILogger<HttpExternalLookup> logger) : IExternalLookup
{
    public const string ClientName = "registry-lookups";

    public async Task<ExternalLookupResult> RunAsync(LookupConnector connector, IReadOnlyDictionary<string, string> identifiers, CancellationToken cancellationToken)
    {
        if (connector.BuildUrl(identifiers) is not { } url)
        {
            return new ExternalLookupResult(true, false, null, null);
        }

        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        foreach (var (name, value) in connector.Headers)
        {
            request.Headers.TryAddWithoutValidation(name, ResolveSecret(value));
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(connector.TimeoutSeconds));
        try
        {
            using var response = await httpFactory.CreateClient(ClientName).SendAsync(request, timeout.Token);
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return new ExternalLookupResult(true, false, null, null);
            }

            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("Lookup connector {Connector} answered {Status}", connector.Id, (int)response.StatusCode);
                return new ExternalLookupResult(false, false, null, null);
            }

            var root = JsonNode.Parse(await response.Content.ReadAsStringAsync(timeout.Token));
            var names = connector.NamePaths
                .Select(kv => (Language: kv.Key, Value: Read(root, kv.Value)?.GetValue<string>()))
                .Where(x => !string.IsNullOrWhiteSpace(x.Value))
                .ToDictionary(x => x.Language, x => x.Value!);
            var profile = new JsonObject();
            foreach (var (field, path) in connector.ProfileMapping)
            {
                if (Read(root, path) is { } value)
                {
                    profile[field] = value.DeepClone();
                }
            }

            return new ExternalLookupResult(true, true, names.Count > 0 ? LocalizedText.From(names) : null, profile.ToJsonString());
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException && !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Lookup connector {Connector} failed", connector.Id);
            return new ExternalLookupResult(false, false, null, null);
        }
    }

    private static JsonNode? Read(JsonNode? root, string path)
    {
        var node = root;
        foreach (var part in path.Split('.'))
        {
            node = node is JsonObject obj && obj.TryGetPropertyValue(part, out var next) ? next : null;
        }

        return node;
    }

    private string ResolveSecret(string value) =>
        value.StartsWith("{secret:", StringComparison.Ordinal) && value.EndsWith('}')
            ? configuration[value["{secret:".Length..^1]] ?? string.Empty
            : value;
}
