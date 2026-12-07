using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Dsp.Applications.Application.Abstractions;
using Dsp.Applications.Domain.Applications;
using Dsp.Platform.Domain;
using Dsp.Platform.Domain.Localization;

namespace Dsp.Applications.Infrastructure.Registry;

/// <summary>
/// Asks the Registry module ("https+http://registry") who the citizen may apply for, with the citizen's own token, so the
/// Registry's rules (representation, authorised services, holder of the item) decide.
/// </summary>
internal sealed class RegistryHttpClient(HttpClient http) : IRegistryClient
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private sealed record ContextResponse(bool Allowed, string? Reason, Guid? EntityId, string? EntityTypeCode, int? EntityVersion, LocalizedText? EntityName,
        Guid? ItemId, string? ItemNumber, string? ItemTypeCode);

    private sealed record CheckResponse(bool Valid, string? Code, string? Message, Dictionary<string, string[]>? Errors);

    public async Task<Result> CheckEntityRegistrationAsync(string serviceCode, string data, CancellationToken cancellationToken)
    {
        using var payload = JsonDocument.Parse(data);
        using var response = await http.PostAsJsonAsync("/api/registry/me/entity-registrations/check", new { serviceCode, data = payload.RootElement }, Json, cancellationToken);
        response.EnsureSuccessStatusCode();
        var check = await response.Content.ReadFromJsonAsync<CheckResponse>(Json, cancellationToken)
            ?? throw new InvalidOperationException("The registry returned no registration check.");
        return check.Valid
            ? Result.Success()
            : Error.Validation(check.Code ?? "Applications.InvalidRegistration", check.Message ?? "The registration data is invalid.", check.Errors);
    }

    public async Task<Result<ApplicantContext>> ResolveAsync(Guid? organizationId, string serviceCode, Guid? itemId, CancellationToken cancellationToken)
    {
        var query = $"service={Uri.EscapeDataString(serviceCode)}"
            + (organizationId is { } o ? $"&entityId={o}" : string.Empty)
            + (itemId is { } i ? $"&itemId={i}" : string.Empty);
        using var response = await http.GetAsync($"/api/registry/me/applicant-context?{query}", cancellationToken);
        if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
        {
            return Error.Forbidden("Applications.CannotActFor", "You cannot apply on behalf of this organisation.");
        }

        response.EnsureSuccessStatusCode();
        var context = await response.Content.ReadFromJsonAsync<ContextResponse>(Json, cancellationToken)
            ?? throw new InvalidOperationException("The registry returned no applicant context.");
        if (!context.Allowed)
        {
            return Error.Validation("Applications.CannotActFor", context.Reason ?? "You cannot apply for this organisation or item.",
                new Dictionary<string, string[]> { [itemId is not null && organizationId is null ? "registryItemId" : "organizationId"] = [context.Reason ?? "Not allowed."] });
        }

        return new ApplicantContext(
            context.EntityId is { } id ? new OnBehalfOf(id, context.EntityVersion ?? 1, context.EntityName ?? LocalizedText.Empty) : null,
            context.ItemId is { } item ? new SubjectItem(item, context.ItemNumber ?? string.Empty, context.ItemTypeCode ?? string.Empty) : null);
    }
}
