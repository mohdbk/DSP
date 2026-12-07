using System.Text.RegularExpressions;

namespace Dsp.Workflow.Domain.Processes;

/// <summary>
/// Placeholders in a "rest" step's path and body: <c>{field:licence/number}</c> (a value in the application data) and
/// <c>{fact:referenceNumber}</c> (a fact about the application, see <see cref="ProcessFacts"/>, or referenceNumber /
/// applicationId). In a path every value is URL-escaped; in a JSON body it is JSON-escaped.
/// </summary>
public static partial class RestTemplate
{
    public static readonly string[] ExtraFacts = ["referenceNumber", "applicationId"];

    [GeneratedRegex(@"\{(field|fact):([^{}]*)\}")]
    private static partial Regex Placeholder();

    [GeneratedRegex(@"^[A-Za-z0-9_]+(/[A-Za-z0-9_]+)*$")]
    private static partial Regex FieldPath();

    public sealed record Ref(string Kind, string Name);

    public static IReadOnlyList<Ref> References(string? template) =>
        string.IsNullOrEmpty(template) ? [] : [.. Placeholder().Matches(template).Select(m => new Ref(m.Groups[1].Value, m.Groups[2].Value))];

    /// <summary>A reason the reference is invalid, or null.</summary>
    public static string? Problem(Ref r) => r.Kind switch
    {
        "field" when !FieldPath().IsMatch(r.Name) => $"'{r.Name}' is not a field path (e.g. licence/number).",
        "fact" when ProcessFacts.Find(r.Name) is not { InputKey.Length: > 0 } && !ExtraFacts.Contains(r.Name) =>
            $"Unknown fact '{r.Name}'. Use {string.Join(", ", ProcessFacts.All.Where(f => f.InputKey.Length > 0).Select(f => f.Code).Concat(ExtraFacts))}.",
        _ => null,
    };

    private static readonly System.Text.Json.JsonSerializerOptions Relaxed = new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>Escapes a value for use inside a JSON string (the body goes to a server, never into HTML).</summary>
    public static string JsonEscape(string value) => System.Text.Json.JsonSerializer.Serialize(value, Relaxed)[1..^1];

    /// <summary>Fills the placeholders; <paramref name="escape"/> escapes each value for its place.</summary>
    public static string Fill(string template, Func<Ref, string?> resolve, Func<string, string> escape) =>
        Placeholder().Replace(template, m => escape(resolve(new Ref(m.Groups[1].Value, m.Groups[2].Value)) ?? string.Empty));
}
