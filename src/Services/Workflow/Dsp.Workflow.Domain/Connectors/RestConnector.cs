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

    public static Result<RestConnector> Create(string code, LocalizedText name, string baseUrl, IReadOnlyDictionary<string, string>? headers, int timeoutSeconds, string actor, DateTimeOffset now, IReadOnlyCollection<string>? requiredLanguages = null)
    {
        if (string.IsNullOrWhiteSpace(code) || code.Length > 64 || !CodePattern().IsMatch(code))
        {
            return Error.Invalid("Workflow.InvalidConnector", "code", Message.Of("connector.code", "Use lower-case letters, digits and dashes (at most 64 characters)."));
        }

        var connector = new RestConnector { Id = code, IsActive = true };
        var updated = connector.Update(name, baseUrl, headers, timeoutSeconds, actor, now, requiredLanguages);
        return updated.IsFailure ? updated.Error : connector;
    }

    public Result Update(LocalizedText name, string baseUrl, IReadOnlyDictionary<string, string>? headers, int timeoutSeconds, string actor, DateTimeOffset now, IReadOnlyCollection<string>? requiredLanguages = null)
    {
        var errors = new FieldErrors();
        errors.RequireText("name", name, requiredLanguages);
        if (!Uri.TryCreate(baseUrl?.Trim(), UriKind.Absolute, out var uri) || uri.Scheme is not ("https" or "http" or "https+http") || !string.IsNullOrEmpty(uri.Query))
            errors.Add("baseUrl", "connector.baseUrl", "Enter a full http(s) address without a query string.");
        if ((headers ?? new Dictionary<string, string>()).Keys.Any(k => !HeaderNamePattern().IsMatch(k))) errors.Add("headers", "connector.headers", "Header names use letters, digits and dashes.");
        if (timeoutSeconds is < 1 or > 60) errors.Add("timeoutSeconds", "connector.timeout", "Use 1 to 60 seconds.");
        if (errors.Any)
        {
            return errors.ToError("Workflow.InvalidConnector");
        }

        (Name, BaseUrl, Headers, TimeoutSeconds, UpdatedAt, UpdatedBy) =
            (name!, baseUrl!.Trim().TrimEnd('/'), new(headers ?? new Dictionary<string, string>()), timeoutSeconds, now, actor);
        return Result.Success();
    }

    public void SetActive(bool active, string actor, DateTimeOffset now) => (IsActive, UpdatedAt, UpdatedBy) = (active, now, actor);

    /// <summary>The full URL of a (filled-in) step path.</summary>
    public string UrlFor(string path) => BaseUrl + "/" + path.TrimStart('/');
}
