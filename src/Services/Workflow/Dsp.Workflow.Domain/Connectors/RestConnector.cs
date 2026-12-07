using System.Text.RegularExpressions;
using Dsp.Platform.Domain;
using Dsp.Platform.Domain.Localization;

namespace Dsp.Workflow.Domain.Connectors;

/// <summary>
/// An external system processes can call ("rest" steps), configured in the back office: a base URL, headers and a
/// time-out. Secrets are never stored here: a header value "{secret:Some:Key}" is read from configuration.
/// </summary>
public sealed partial class RestConnector : AggregateRoot<string>
{
    private RestConnector() { } // EF Core

    public LocalizedText Name { get; private set; } = null!;

    /// <summary>e.g. "https://licensing.example.ae/api"; a step's path is appended.</summary>
    public string BaseUrl { get; private set; } = null!;

    public Dictionary<string, string> Headers { get; private set; } = [];
    public int TimeoutSeconds { get; private set; } = 10;
    public bool IsActive { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public string UpdatedBy { get; private set; } = null!;

    [GeneratedRegex("^[a-z][a-z0-9]*(-[a-z0-9]+)*$")]
    public static partial Regex CodePattern();

    [GeneratedRegex("^[A-Za-z0-9-]{1,100}$")]
    private static partial Regex HeaderNamePattern();

    public static Result<RestConnector> Create(string code, LocalizedText name, string baseUrl, IReadOnlyDictionary<string, string>? headers, int timeoutSeconds, string actor, DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(code) || code.Length > 64 || !CodePattern().IsMatch(code))
        {
            return Error.Validation("Workflow.InvalidConnector", "Use lower-case letters, digits and dashes.", new Dictionary<string, string[]> { ["code"] = ["Invalid code."] });
        }

        var connector = new RestConnector { Id = code, IsActive = true };
        var updated = connector.Update(name, baseUrl, headers, timeoutSeconds, actor, now);
        return updated.IsFailure ? updated.Error : connector;
    }

    public Result Update(LocalizedText name, string baseUrl, IReadOnlyDictionary<string, string>? headers, int timeoutSeconds, string actor, DateTimeOffset now)
    {
        var errors = new Dictionary<string, string[]>();
        if (name is null || name.IsEmpty) errors["name"] = ["A name is required."];
        if (!Uri.TryCreate(baseUrl?.Trim(), UriKind.Absolute, out var uri) || uri.Scheme is not ("https" or "http" or "https+http") || !string.IsNullOrEmpty(uri.Query))
            errors["baseUrl"] = ["An absolute http(s) URL without a query string."];
        if ((headers ?? new Dictionary<string, string>()).Keys.Any(k => !HeaderNamePattern().IsMatch(k))) errors["headers"] = ["Header names use letters, digits and dashes."];
        if (timeoutSeconds is < 1 or > 60) errors["timeoutSeconds"] = ["Between 1 and 60 seconds."];
        if (errors.Count > 0)
        {
            return Error.Validation("Workflow.InvalidConnector", "The connector is invalid.", errors);
        }

        (Name, BaseUrl, Headers, TimeoutSeconds, UpdatedAt, UpdatedBy) =
            (name!, baseUrl!.Trim().TrimEnd('/'), new(headers ?? new Dictionary<string, string>()), timeoutSeconds, now, actor);
        return Result.Success();
    }

    public void SetActive(bool active, string actor, DateTimeOffset now) => (IsActive, UpdatedAt, UpdatedBy) = (active, now, actor);

    /// <summary>The full URL of a (filled-in) step path.</summary>
    public string UrlFor(string path) => BaseUrl + "/" + path.TrimStart('/');
}
