using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Dsp.Platform.Application.Abstractions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Dsp.Platform.Infrastructure.Http;

/// <summary>
/// <see cref="IOrganizationAccess"/> over the Registry module's citizen API ("https+http://registry"), called with the
/// citizen's own token so the Registry's representation rules decide. One instance per request: answers are cached.
/// </summary>
internal sealed class RegistryOrganizationAccess(HttpClient http, ICurrentUser user) : IOrganizationAccess
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private readonly Dictionary<(Guid, string?), bool> _canAct = [];
    private IReadOnlySet<Guid>? _represented;

    private sealed record OrganizationRow(Guid Id);

    private sealed record Page(List<OrganizationRow> Items);

    private sealed record CanActRow(bool Allowed);

    public async Task<IReadOnlySet<Guid>> RepresentedAsync(CancellationToken cancellationToken)
    {
        if (_represented is not null)
        {
            return _represented;
        }

        if (!user.IsAuthenticated || user.Kind != UserKind.Citizen)
        {
            return _represented = new HashSet<Guid>();
        }

        var rows = (await http.GetFromJsonAsync<Page>("/api/registry/me/entities?pageSize=100", Json, cancellationToken))?.Items ?? [];
        return _represented = rows.Select(r => r.Id).ToHashSet();
    }

    public async Task<bool> CanActAsync(Guid organizationId, string? serviceCode, CancellationToken cancellationToken)
    {
        if (_canAct.TryGetValue((organizationId, serviceCode), out var known))
        {
            return known;
        }

        if (!user.IsAuthenticated || user.Kind != UserKind.Citizen)
        {
            return _canAct[(organizationId, serviceCode)] = false;
        }

        var url = $"/api/registry/me/entities/{organizationId}/can-act" + (serviceCode is null ? string.Empty : $"?service={Uri.EscapeDataString(serviceCode)}");
        using var response = await http.GetAsync(url, cancellationToken);
        var allowed = response.StatusCode != HttpStatusCode.NotFound
            && response.EnsureSuccessStatusCode().IsSuccessStatusCode
            && (await response.Content.ReadFromJsonAsync<CanActRow>(Json, cancellationToken))?.Allowed == true;
        return _canAct[(organizationId, serviceCode)] = allowed;
    }
}

public static class OrganizationAccessExtensions
{
    /// <summary>Registers <see cref="IOrganizationAccess"/> (idempotent: several modules in one host may call it).</summary>
    public static IHostApplicationBuilder AddOrganizationAccess(this IHostApplicationBuilder builder)
    {
        if (builder.Services.Any(d => d.ServiceType == typeof(IOrganizationAccess)))
        {
            return builder;
        }

        builder.Services.AddHttpClient<IOrganizationAccess, RegistryOrganizationAccess>(client =>
                client.BaseAddress = new Uri(builder.Configuration["Services:Registry"] ?? "https+http://registry"))
            .ForwardUserCredentials();
        return builder;
    }
}
