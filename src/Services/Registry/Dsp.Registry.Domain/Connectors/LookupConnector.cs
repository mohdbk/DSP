using System.Text.RegularExpressions;
using Dsp.Platform.Domain;
using Dsp.Platform.Domain.Localization;

namespace Dsp.Registry.Domain.Connectors;

/// <summary>
/// A lookup in an external system (e.g. the licensing system), configured in the back office: a URL template whose
/// {placeholders} are filled with an entity's identifier values, optional headers, and how to read the answer into the
/// entity's name and profile. Secrets are never stored here: a header value "{secret:Some:Key}" is read from configuration.
/// </summary>
public sealed partial class LookupConnector : AggregateRoot<string>
{
    private LookupConnector() { } // EF Core

    public LocalizedText Name { get; private set; } = null!;

    /// <summary>e.g. "https://licensing.example.ae/api/licences/{issuingAuthority}/{tradeLicenseNumber}".</summary>
    public string UrlTemplate { get; private set; } = null!;

    public Dictionary<string, string> Headers { get; private set; } = [];
    public int TimeoutSeconds { get; private set; } = 10;

    /// <summary>Dot paths in the response for the entity's name per language, e.g. { "en": "nameEn", "ar": "nameAr" }.</summary>
    public Dictionary<string, string> NamePaths { get; private set; } = [];

    /// <summary>Profile field → dot path in the response, e.g. { "legalForm": "legal.form", "activities": "activities" }.</summary>
    public Dictionary<string, string> ProfileMapping { get; private set; } = [];

    public bool IsActive { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public string UpdatedBy { get; private set; } = null!;

    [GeneratedRegex("^[a-z][a-z0-9]*(-[a-z0-9]+)*$")]
    private static partial Regex CodePattern();

    [GeneratedRegex(@"^[A-Za-z0-9_]+(\.[A-Za-z0-9_]+)*$")]
    private static partial Regex PathPattern();

    [GeneratedRegex("^[A-Za-z0-9-]{1,100}$")]
    private static partial Regex HeaderNamePattern();

    public static Result<LookupConnector> Create(string code, LocalizedText name, string urlTemplate, IReadOnlyDictionary<string, string>? headers, int timeoutSeconds,
        IReadOnlyDictionary<string, string>? namePaths, IReadOnlyDictionary<string, string>? profileMapping, string actor, DateTimeOffset now, IReadOnlyCollection<string>? requiredLanguages = null)
    {
        if (string.IsNullOrWhiteSpace(code) || code.Length > 64 || !CodePattern().IsMatch(code))
        {
            return Error.Invalid("Registry.InvalidConnector", "code", Message.Of("connector.code", "Use lower-case letters, digits and dashes (at most 64 characters)."));
        }

        var connector = new LookupConnector { Id = code, IsActive = true };
        var updated = connector.Update(name, urlTemplate, headers, timeoutSeconds, namePaths, profileMapping, actor, now, requiredLanguages);
        return updated.IsFailure ? updated.Error : connector;
    }

    public Result Update(LocalizedText name, string urlTemplate, IReadOnlyDictionary<string, string>? headers, int timeoutSeconds,
        IReadOnlyDictionary<string, string>? namePaths, IReadOnlyDictionary<string, string>? profileMapping, string actor, DateTimeOffset now, IReadOnlyCollection<string>? requiredLanguages = null)
    {
        var errors = new FieldErrors();
        errors.RequireText("name", name, requiredLanguages);
        var probe = (urlTemplate ?? string.Empty).Replace("{", string.Empty, StringComparison.Ordinal).Replace("}", string.Empty, StringComparison.Ordinal);
        if (!Uri.TryCreate(probe, UriKind.Absolute, out var uri) || (uri.Scheme != "https" && uri.Scheme != "http" && !uri.Scheme.StartsWith("https+http", StringComparison.Ordinal)))
            errors.Add("urlTemplate", "connector.url", "Enter a full http(s) address. Placeholders such as {identifierKey} are filled from the entity's identifiers.");
        if ((headers ?? new Dictionary<string, string>()).Keys.Any(k => !HeaderNamePattern().IsMatch(k))) errors.Add("headers", "connector.headers", "Header names use letters, digits and dashes.");
        if (timeoutSeconds is < 1 or > 60) errors.Add("timeoutSeconds", "connector.timeout", "Use 1 to 60 seconds.");
        if ((namePaths ?? new Dictionary<string, string>()).Values.Concat((profileMapping ?? new Dictionary<string, string>()).Values).Any(p => !PathPattern().IsMatch(p ?? string.Empty)))
            errors.Add("profileMapping", "connector.paths", "Write paths as property names joined by dots, such as licence.legalForm.");
        if (errors.Any)
        {
            return errors.ToError("Registry.InvalidConnector");
        }

        (Name, UrlTemplate, Headers, TimeoutSeconds, NamePaths, ProfileMapping, UpdatedAt, UpdatedBy) =
            (name!, urlTemplate!.Trim(), new(headers ?? new Dictionary<string, string>()), timeoutSeconds,
             new(namePaths ?? new Dictionary<string, string>()), new(profileMapping ?? new Dictionary<string, string>()), now, actor);
        return Result.Success();
    }

    public void SetActive(bool active, string actor, DateTimeOffset now) => (IsActive, UpdatedAt, UpdatedBy) = (active, now, actor);

    /// <summary>The URL for these identifier values (each escaped); null when a placeholder has no value.</summary>
    public string? BuildUrl(IReadOnlyDictionary<string, string> identifiers)
    {
        var url = UrlTemplate;
        foreach (Match placeholder in Regex.Matches(UrlTemplate, @"\{([A-Za-z0-9]+)\}"))
        {
            var key = placeholder.Groups[1].Value;
            if (!identifiers.TryGetValue(key, out var value) || string.IsNullOrWhiteSpace(value))
            {
                return null;
            }

            url = url.Replace(placeholder.Value, Uri.EscapeDataString(value.Trim()), StringComparison.Ordinal);
        }

        return url;
    }
}
