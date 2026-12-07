using System.Security.Claims;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Dsp.Gateway;

public sealed class DevTokenSettings
{
    public bool Enabled { get; set; }
    public string Issuer { get; set; } = "dsp-dev";
    public string Audience { get; set; } = "dsp-api";
    public string SigningKey { get; set; } = string.Empty;
}

/// <summary>
/// DEVELOPMENT ONLY: mints tokens that services accept when Auth:DevTokens:Enabled is true in Development,
/// so the platform can be exercised without the real IdentityServer / AD FS. Never mapped outside Development.
/// </summary>
internal static class DevTokens
{
    public sealed record DevTokenRequest(
        string Kind, string? Sub, string? Name, string? NameAr, string? EmiratesId, string? Email,
        string[]? Permissions, string[]? Roles, string[]? Groups);

    public static void MapDevTokenEndpoint(this WebApplication app) =>
        app.MapPost("/dev/token", (DevTokenRequest request, IOptions<DevTokenSettings> options) =>
        {
            var settings = options.Value;
            if (!settings.Enabled || settings.SigningKey.Length < 32)
            {
                return Results.Problem("Dev tokens are disabled (Auth:DevTokens).", statusCode: StatusCodes.Status404NotFound);
            }

            var staff = string.Equals(request.Kind, "staff", StringComparison.OrdinalIgnoreCase);
            var claims = new List<Claim>
            {
                new("sub", request.Sub ?? (staff ? "officer@dsp.local" : "citizen-001")),
                new("name", request.Name ?? (staff ? "Test Officer" : "Test Citizen")),
                new("fullnameen", request.Name ?? (staff ? "Test Officer" : "Test Citizen")),
                new("fullnamear", request.NameAr ?? (staff ? "موظف تجريبي" : "مواطن تجريبي")),
                new("dsp_kind", staff ? "Staff" : "Citizen"),
            };

            if (request.Email is not null) claims.Add(new("email", request.Email));
            // People are matched by Emirates ID (e.g. representatives), so never give two dev users the same one.
            if (!staff && !string.IsNullOrWhiteSpace(request.EmiratesId)) claims.Add(new("EmiratesId", request.EmiratesId));
            claims.AddRange((request.Permissions ?? []).Select(p => new Claim("dsp_perm", p)));
            claims.AddRange((request.Roles ?? []).Select(r => new Claim("dsp_role", r)));
            claims.AddRange((request.Groups ?? []).Select(g => new Claim("group", g)));

            var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
            {
                Issuer = settings.Issuer,
                Audience = settings.Audience,
                Subject = new ClaimsIdentity(claims),
                Expires = DateTime.UtcNow.AddHours(8),
                SigningCredentials = new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(settings.SigningKey)), SecurityAlgorithms.HmacSha256),
            });

            return Results.Ok(new { access_token = token, token_type = "Bearer", expires_in = 8 * 3600 });
        }).WithTags("Development");
}
