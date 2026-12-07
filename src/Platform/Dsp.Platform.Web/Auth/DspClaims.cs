namespace Dsp.Platform.Web.Auth;

public static class DspSchemes
{
    public const string Selector = "Bearer";
    public const string Citizen = "Citizen";
    public const string Staff = "Staff";
    public const string Dev = "Dev";
}

public static class DspPolicies
{
    /// <summary>Signed in through the citizen identity server.</summary>
    public const string Citizen = "dsp:citizen";

    /// <summary>Signed in through AD FS. Fine-grained access uses permission policies (<see cref="PermissionPolicy"/>).</summary>
    public const string Staff = "dsp:staff";

    /// <summary>Any signed-in user, citizen or staff.</summary>
    public const string Authenticated = "dsp:authenticated";
}

/// <summary>Normalised claims added by DSP after token validation, so application code never depends on IdP-specific shapes.</summary>
public static class DspClaimTypes
{
    public const string Kind = "dsp_kind";

    /// <summary>Only honoured on locally minted development tokens.</summary>
    public const string DevPermission = "dsp_perm";

    /// <summary>Only honoured on locally minted development tokens.</summary>
    public const string DevRole = "dsp_role";
}
