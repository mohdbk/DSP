using System.Security.Claims;
using Dsp.Access.Application.Roles;
using Dsp.Platform.Application.Abstractions;
using Dsp.Platform.Web.Auth;

namespace Dsp.Access.Api.Auth;

/// <summary>Reads every subject identifier and AD group the caller's (AD FS) token carries.</summary>
internal sealed class ClaimsCallerIdentity(IHttpContextAccessor accessor, ICurrentUser user) : ICallerIdentity
{
    private static readonly string[] IdentifierClaims = ["sub", "upn", "unique_name", ClaimTypes.NameIdentifier, ClaimTypes.Upn];

    public IReadOnlyList<string> Identifiers =>
        [.. IdentifierClaims
            .Select(t => accessor.HttpContext?.User.FindFirstValue(t))
            .OfType<string>()
            .Where(v => v.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)];

    public IReadOnlyList<string> Groups => user.Groups;
}

/// <summary>Effective access computed from the Access database (no HTTP, no cache — always current).</summary>
internal sealed class LocalAccessResolver(IHttpContextAccessor accessor, ICallerIdentity caller, EffectiveAccessService effective) : IAccessResolver
{
    private UserAccess? _resolved;

    public async Task<UserAccess> GetCurrentAsync(CancellationToken cancellationToken = default)
    {
        if (_resolved is not null)
        {
            return _resolved;
        }

        var principal = accessor.HttpContext?.User;
        if (principal?.FindFirstValue(DspClaimTypes.Kind) != nameof(UserKind.Staff))
        {
            return _resolved = UserAccess.None;
        }

        // Locally minted development tokens carry their permissions directly (same rule as the Platform resolver).
        if (principal.Identity?.AuthenticationType == DspSchemes.Dev)
        {
            return _resolved = new UserAccess(
                principal.FindAll(DspClaimTypes.DevRole).Select(c => c.Value).ToHashSet(),
                principal.FindAll(DspClaimTypes.DevPermission).Select(c => c.Value).ToHashSet());
        }

        var access = await effective.ComputeAsync(caller.Identifiers, caller.Groups, cancellationToken);
        return _resolved = new UserAccess(access.Roles, access.Permissions);
    }
}
