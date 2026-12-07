using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using Dsp.Platform.Application.Abstractions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace Dsp.Platform.Web.Auth;

public static class PermissionPolicy
{
    public const string Prefix = "perm:";

    public static string For(string permission) => Prefix + permission;
}

public static class PermissionEndpointExtensions
{
    /// <summary>Requires a signed-in staff member whose roles grant <paramref name="permission"/>.</summary>
    public static TBuilder RequirePermission<TBuilder>(this TBuilder builder, string permission)
        where TBuilder : IEndpointConventionBuilder =>
        builder.RequireAuthorization(PermissionPolicy.For(permission));
}

public sealed record PermissionRequirement(string Permission) : IAuthorizationRequirement;

internal sealed record PermissionSchemes(string[] Schemes);

/// <summary>Builds "perm:{code}" policies on the fly, so endpoints never need policies registered up front.</summary>
internal sealed class PermissionPolicyProvider(IOptions<AuthorizationOptions> options, PermissionSchemes schemes)
    : DefaultAuthorizationPolicyProvider(options)
{
    public override async Task<AuthorizationPolicy?> GetPolicyAsync(string policyName)
    {
        if (!policyName.StartsWith(PermissionPolicy.Prefix, StringComparison.Ordinal))
        {
            return await base.GetPolicyAsync(policyName);
        }

        return new AuthorizationPolicyBuilder(schemes.Schemes)
            .RequireClaim(DspClaimTypes.Kind, nameof(UserKind.Staff))
            .AddRequirements(new PermissionRequirement(policyName[PermissionPolicy.Prefix.Length..]))
            .Build();
    }
}

internal sealed class PermissionAuthorizationHandler(IAccessResolver access) : AuthorizationHandler<PermissionRequirement>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, PermissionRequirement requirement)
    {
        if ((await access.GetCurrentAsync()).Has(requirement.Permission))
        {
            context.Succeed(requirement);
        }
    }
}

public static class AccessResolverExtensions
{
    /// <summary>Default resolver: asks the Access service (forwarding the caller's token) and caches the answer briefly.</summary>
    public static IServiceCollection AddDspAccessResolver(this IServiceCollection services)
    {
        services.AddHybridCache();
        services.AddHttpClient(HttpAccessResolver.ClientName, c => c.BaseAddress = new Uri("https+http://access"));
        services.TryAddScoped<IAccessResolver, HttpAccessResolver>();
        services.TryAddSingleton<IAccessCache, HybridAccessCache>();
        return services;
    }
}

/// <summary>
/// Calls GET /api/access/me on the Access service with the caller's own bearer token, so no service-to-service
/// secret is needed and the Access service applies the same authentication. Cached per user for one minute as a safety
/// net; AccessChanged events clear the cache at once (<see cref="IAccessCache"/>).
/// </summary>
internal sealed class HttpAccessResolver(IHttpContextAccessor accessor, IHttpClientFactory httpClientFactory, HybridCache cache)
    : IAccessResolver
{
    public const string ClientName = "access";

    /// <summary>Tag on every cached entry, so one AccessChanged event clears them all (see <see cref="HybridAccessCache"/>).</summary>
    public const string CacheTag = "dsp:access";
    private static readonly HybridCacheEntryOptions CacheOptions = new() { Expiration = TimeSpan.FromMinutes(1), LocalCacheExpiration = TimeSpan.FromMinutes(1) };

    private UserAccess? _resolved;

    public async Task<UserAccess> GetCurrentAsync(CancellationToken cancellationToken = default)
    {
        if (_resolved is not null)
        {
            return _resolved;
        }

        var http = accessor.HttpContext;
        var principal = http?.User;
        if (principal?.FindFirstValue(DspClaimTypes.Kind) != nameof(UserKind.Staff))
        {
            return _resolved = UserAccess.None;
        }

        if (principal.Identity?.AuthenticationType == DspSchemes.Dev)
        {
            return _resolved = new UserAccess(
                principal.FindAll(DspClaimTypes.DevRole).Select(c => c.Value).ToHashSet(),
                principal.FindAll(DspClaimTypes.DevPermission).Select(c => c.Value).ToHashSet());
        }

        var userId = principal.FindFirstValue("sub") ?? principal.FindFirstValue("upn") ?? principal.FindFirstValue("unique_name") ?? string.Empty;
        var token = http!.Request.Headers.Authorization.ToString();

        var dto = await cache.GetOrCreateAsync(
            $"dsp:access:{userId}",
            async ct =>
            {
                var client = httpClientFactory.CreateClient(ClientName);
                using var request = new HttpRequestMessage(HttpMethod.Get, "/api/access/me");
                request.Headers.Authorization = AuthenticationHeaderValue.Parse(token);
                using var response = await client.SendAsync(request, ct);
                response.EnsureSuccessStatusCode();
                return await response.Content.ReadFromJsonAsync<AccessDto>(ct) ?? new AccessDto([], []);
            },
            CacheOptions,
            [CacheTag],
            cancellationToken: cancellationToken);

        return _resolved = new UserAccess(dto.Roles.ToHashSet(StringComparer.OrdinalIgnoreCase), dto.Permissions.ToHashSet(StringComparer.Ordinal));
    }

    private sealed record AccessDto(string[] Roles, string[] Permissions);
}

internal sealed class HybridAccessCache(HybridCache cache) : IAccessCache
{
    public Task InvalidateAllAsync(CancellationToken cancellationToken = default) =>
        cache.RemoveByTagAsync(HttpAccessResolver.CacheTag, cancellationToken).AsTask();
}
