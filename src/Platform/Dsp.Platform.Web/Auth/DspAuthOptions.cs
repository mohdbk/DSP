namespace Dsp.Platform.Web.Auth;

/// <summary>Bound from the "Auth" configuration section.</summary>
public sealed class DspAuthOptions
{
    public const string SectionName = "Auth";

    /// <summary>Citizens: the organisation's IdentityServer (UAE PASS / local accounts are federated there).</summary>
    public IssuerOptions Citizen { get; set; } = new();

    /// <summary>Back-office staff: AD FS (OIDC). Users/AD groups are mapped to roles → permissions in the Access service.</summary>
    public StaffIssuerOptions Staff { get; set; } = new();

    /// <summary>Locally minted tokens for development/integration tests. Never enable outside Development.</summary>
    public DevTokenOptions DevTokens { get; set; } = new();
}

public class IssuerOptions
{
    public string Authority { get; set; } = string.Empty;

    /// <summary>Additional accepted "iss" values (AD FS access tokens use http://host/adfs/services/trust).</summary>
    public string[] ValidIssuers { get; set; } = [];

    /// <summary>Expected "aud". Empty disables the audience check (then <see cref="RequiredScope"/> should be set).</summary>
    public string Audience { get; set; } = string.Empty;

    /// <summary>Scope that must be present in the "scope" claim, e.g. "dsp-api".</summary>
    public string RequiredScope { get; set; } = string.Empty;

    public bool RequireHttpsMetadata { get; set; } = true;
}

/// <summary>AD FS. Authorization is permission-based and resolved by the Access service, not from token roles.</summary>
public sealed class StaffIssuerOptions : IssuerOptions;

public sealed class DevTokenOptions
{
    public bool Enabled { get; set; }
    public string Issuer { get; set; } = "dsp-dev";
    public string Audience { get; set; } = "dsp-api";

    /// <summary>HMAC key (min 32 chars). Shared by the gateway (minting) and services (validation) in development only.</summary>
    public string SigningKey { get; set; } = string.Empty;
}
