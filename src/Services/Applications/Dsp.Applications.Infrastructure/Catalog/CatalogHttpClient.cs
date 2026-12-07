using System.Net;
using System.Text.Json;
using Dsp.Applications.Application.Abstractions;
using Dsp.Applications.Domain.Applications;
using Dsp.Platform.Domain.Localization;

namespace Dsp.Applications.Infrastructure.Catalog;

/// <summary>
/// Reads the current published service version from the Catalog service ("https+http://catalog" via Aspire service
/// discovery; retries/circuit breaker from ServiceDefaults). Services share no code — only HTTP/JSON contracts.
/// </summary>
internal sealed class CatalogHttpClient(HttpClient http) : ICatalogClient
{
    public async Task<ServiceSnapshot?> GetPublishedServiceAsync(Guid serviceId, CancellationToken cancellationToken)
    {
        using var response = await http.GetAsync($"/api/catalog/services/{serviceId}", cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        using var json = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
        var root = json.RootElement;
        var document = root.GetProperty("document");

        if (!document.TryGetProperty("application", out var application)
            || (application.TryGetProperty("mode", out var mode) && mode.GetString() == "external")
            || !application.TryGetProperty("form", out var form) || !form.TryGetProperty("schema", out var schema))
        {
            return null; // external services are not applied for through DSP
        }

        var fee = 0m;
        if (document.TryGetProperty("fees", out var fees) && fees.TryGetProperty("summary", out var summary)
            && summary.TryGetProperty("type", out var type) && type.GetString() != "none" && summary.TryGetProperty("amount", out var amount))
        {
            fee = amount.GetDecimal();
        }

        var currency = document.TryGetProperty("fees", out var f) && f.TryGetProperty("summary", out var s) && s.TryGetProperty("currency", out var c)
            ? c.GetString() ?? string.Empty : string.Empty; // empty: the default currency, resolved where the amount is charged

        return new ServiceSnapshot(
            root.GetProperty("id").GetGuid(),
            root.GetProperty("version").GetInt32(),
            document.GetProperty("code").GetString()!,
            JsonSerializer.Deserialize<LocalizedText>(document.GetProperty("name").GetRawText()) ?? LocalizedText.Empty,
            fee,
            currency,
            root.GetProperty("isActive").GetBoolean(),
            application.TryGetProperty("workflow", out var wf) && wf.TryGetProperty("definitionId", out var def) ? def.GetString() : null,
            schema.GetRawText(),
            form.TryGetProperty("uiSchema", out var ui) ? ui.GetRawText() : "{}",
            document.TryGetProperty("documentGroups", out var groups) ? groups.GetRawText() : "[]",
            application.TryGetProperty("registry", out var registry) && registry.TryGetProperty("registersEntities", out var registers)
                && registers.ValueKind == JsonValueKind.True,
            application.TryGetProperty("rules", out var rules) && rules.ValueKind == JsonValueKind.Array ? rules.GetRawText() : "[]");
    }
}
