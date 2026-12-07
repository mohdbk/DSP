using System.Security.Claims;
using Dsp.Platform.Application.Abstractions;
using Dsp.Platform.Domain.Localization;
using Microsoft.AspNetCore.Http;

namespace Dsp.Platform.Web.Auth;

/// <summary>Maps IdP-specific claims (IdentityServer / AD FS) to the platform's <see cref="ICurrentUser"/>.</summary>
internal sealed class HttpCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    private ClaimsPrincipal Principal => accessor.HttpContext?.User ?? new ClaimsPrincipal();

    public bool IsAuthenticated => Principal.Identity?.IsAuthenticated == true;

    public UserKind Kind => Enum.TryParse<UserKind>(Find(DspClaimTypes.Kind), out var kind) ? kind : UserKind.Anonymous;

    public string UserId => Find("sub", "upn", "unique_name", ClaimTypes.NameIdentifier)
        ?? throw new InvalidOperationException("The token has no subject claim.");

    public string? EmiratesId => Find("EmiratesId", "emirates_id", "emiratesid", "idn");

    public string? Email => Find("email", "upn");

    /// <summary>
    /// Per-language names: "fullname{lang}" claims (UAE PASS via IdentityServer issues fullnameen / fullnamear),
    /// plus the generic name claim for English when nothing else exists.
    /// </summary>
    public LocalizedText Name
    {
        get
        {
            var names = Principal.Claims
                .Where(c => c.Type.StartsWith("fullname", StringComparison.OrdinalIgnoreCase) && c.Type.Length > "fullname".Length)
                .Select(c => new KeyValuePair<string, string>(c.Type["fullname".Length..].ToLowerInvariant(), c.Value))
                .ToList();
            if (names.Count == 0 && Find("name", "unique_name", "preferred_username", "upn") is { } fallback)
            {
                names.Add(new("en", fallback));
            }

            return names.Count == 0 ? LocalizedText.Of(("en", UserId)) : LocalizedText.From(names);
        }
    }

    /// <summary>AD group claims (names or SIDs, per the AD FS claim rules).</summary>
    public IReadOnlyList<string> Groups => [.. Principal.FindAll(c => c.Type is "group" or "groups" or "http://schemas.xmlsoap.org/claims/Group" or "http://schemas.microsoft.com/ws/2008/06/identity/claims/groupsid").Select(c => c.Value).Distinct()];

    private string? Find(params string[] types) =>
        types.Select(t => Principal.FindFirst(t)?.Value).FirstOrDefault(v => !string.IsNullOrWhiteSpace(v));
}
