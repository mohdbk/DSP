using System.Security.Claims;
using System.Text;
using Dsp.Platform.Application.Abstractions;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Dsp.Platform.Web.Auth;

public static class AuthenticationExtensions
{
    /// <summary>
    /// Multi-issuer JWT bearer authentication:
    /// a policy scheme peeks at the token's "iss" and forwards to the Citizen (IdentityServer), Staff (AD FS) or Dev scheme.
    /// </summary>
    public static IHostApplicationBuilder AddDspAuthentication(this IHostApplicationBuilder builder)
    {
        var options = builder.Configuration.GetSection(DspAuthOptions.SectionName).Get<DspAuthOptions>() ?? new DspAuthOptions();
        var devEnabled = options.DevTokens.Enabled && builder.Environment.IsDevelopment();
        var staffIssuers = Issuers(options.Staff);

        var auth = builder.Services
            .AddAuthentication(DspSchemes.Selector)
            .AddPolicyScheme(DspSchemes.Selector, "Select by issuer", o => o.ForwardDefaultSelector = context =>
            {
                var issuer = ReadIssuer(context);
                if (devEnabled && issuer == options.DevTokens.Issuer)
                {
                    return DspSchemes.Dev;
                }

                return issuer is not null && staffIssuers.Contains(issuer) ? DspSchemes.Staff : DspSchemes.Citizen;
            })
            .AddJwtBearer(DspSchemes.Citizen, o => ConfigureIssuer(o, options.Citizen, DspSchemes.Citizen, OnCitizenValidated))
            .AddJwtBearer(DspSchemes.Staff, o => ConfigureIssuer(o, options.Staff, DspSchemes.Staff, OnStaffValidated));

        if (devEnabled)
        {
            auth.AddJwtBearer(DspSchemes.Dev, o =>
            {
                o.MapInboundClaims = false;
                o.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = options.DevTokens.Issuer,
                    ValidAudience = options.DevTokens.Audience,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(options.DevTokens.SigningKey)),
                    AuthenticationType = DspSchemes.Dev,
                    NameClaimType = "name",
                };
            });
        }

        string[] allSchemes = devEnabled
            ? [DspSchemes.Citizen, DspSchemes.Staff, DspSchemes.Dev]
            : [DspSchemes.Citizen, DspSchemes.Staff];

        builder.Services.AddAuthorizationBuilder()
            .AddPolicy(DspPolicies.Authenticated, p => p.AddAuthenticationSchemes(allSchemes).RequireAuthenticatedUser())
            .AddPolicy(DspPolicies.Citizen, p => p.AddAuthenticationSchemes(allSchemes)
                .RequireClaim(DspClaimTypes.Kind, nameof(UserKind.Citizen)))
            .AddPolicy(DspPolicies.Staff, p => p.AddAuthenticationSchemes(allSchemes)
                .RequireClaim(DspClaimTypes.Kind, nameof(UserKind.Staff)));

        // "perm:{code}" policies are created on demand and evaluated against the Access service.
        builder.Services.AddSingleton(new PermissionSchemes(allSchemes));
        builder.Services.AddSingleton<IAuthorizationPolicyProvider, PermissionPolicyProvider>();
        builder.Services.AddScoped<IAuthorizationHandler, PermissionAuthorizationHandler>();
        builder.Services.AddDspAccessResolver();

        builder.Services.AddHttpContextAccessor();
        builder.Services.AddScoped<ICurrentUser, HttpCurrentUser>();
        builder.Services.AddSingleton<IUserCredentials, HttpUserCredentials>();
        return builder;
    }

    private static HashSet<string> Issuers(IssuerOptions o) =>
        new(o.ValidIssuers.Append(o.Authority).Where(i => !string.IsNullOrWhiteSpace(i)).Select(i => i.TrimEnd('/')), StringComparer.OrdinalIgnoreCase);

    private static void ConfigureIssuer(JwtBearerOptions o, IssuerOptions issuer, string scheme, Func<TokenValidatedContext, Task> onValidated)
    {
        o.Authority = issuer.Authority;
        o.RequireHttpsMetadata = issuer.RequireHttpsMetadata;
        o.MapInboundClaims = false;
        o.TokenValidationParameters.ValidIssuers = Issuers(issuer);
        o.TokenValidationParameters.ValidateAudience = !string.IsNullOrWhiteSpace(issuer.Audience);
        o.TokenValidationParameters.ValidAudience = issuer.Audience;
        o.TokenValidationParameters.AuthenticationType = scheme;
        o.TokenValidationParameters.NameClaimType = "name";
        o.Events = new JwtBearerEvents
        {
            OnTokenValidated = async ctx =>
            {
                if (!HasScope(ctx.Principal, issuer.RequiredScope))
                {
                    ctx.Fail($"Required scope '{issuer.RequiredScope}' is missing.");
                    return;
                }

                await onValidated(ctx);
            },
        };
    }

    private static Task OnCitizenValidated(TokenValidatedContext ctx)
    {
        ((ClaimsIdentity)ctx.Principal!.Identity!).AddClaim(new Claim(DspClaimTypes.Kind, nameof(UserKind.Citizen)));
        return Task.CompletedTask;
    }

    private static Task OnStaffValidated(TokenValidatedContext ctx)
    {
        ((ClaimsIdentity)ctx.Principal!.Identity!).AddClaim(new Claim(DspClaimTypes.Kind, nameof(UserKind.Staff)));
        return Task.CompletedTask;
    }

    private static bool HasScope(ClaimsPrincipal? principal, string requiredScope)
    {
        if (string.IsNullOrWhiteSpace(requiredScope))
        {
            return true;
        }

        // IdentityServer emits one "scope" claim per scope; some issuers emit a space-separated string.
        return principal?.FindAll("scope").SelectMany(c => c.Value.Split(' ')).Contains(requiredScope) == true;
    }

    private static string? ReadIssuer(HttpContext context)
    {
        var header = context.Request.Headers.Authorization.ToString();
        if (!header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var token = header["Bearer ".Length..].Trim();
        var handler = new JsonWebTokenHandler();
        return handler.CanReadToken(token) ? handler.ReadJsonWebToken(token).Issuer.TrimEnd('/') : null;
    }
}
