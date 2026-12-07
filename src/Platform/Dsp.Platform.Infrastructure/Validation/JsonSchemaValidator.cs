using System.Collections.Concurrent;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Json.Schema;

namespace Dsp.Platform.Infrastructure.Validation;

/// <summary>
/// Validates JSON against a JSON Schema with full draft-07+ support (including if/then/else, so conditional form fields
/// are enforced on the server, not only in the browser). Errors are keyed by slash paths, e.g. "student/fullName";
/// a missing required property is reported at its own path.
/// </summary>
public static partial class JsonSchemaValidator
{
    private static readonly ConcurrentDictionary<string, JsonSchema> Schemas = new();

    private static readonly EvaluationOptions Options = new() { OutputFormat = OutputFormat.List, RequireFormatValidation = true };

    [GeneratedRegex("\"([^\"]+)\"")]
    private static partial Regex Quoted();

    /// <returns>Errors by path; empty when valid.</returns>
    public static Dictionary<string, string[]> Validate(string schemaJson, string json)
    {
        var schema = Schemas.GetOrAdd(schemaJson, JsonSchema.FromText);
        var result = schema.Evaluate(JsonNode.Parse(json), Options);
        var errors = new Dictionary<string, string[]>();
        if (result.IsValid)
        {
            return errors;
        }

        foreach (var detail in result.Details.Where(d => d.HasErrors && d.Errors is not null))
        {
            // JSON Pointer "/student/fullName" → "student/fullName" (~1 = "/", ~0 = "~").
            var basePath = string.Join('/', detail.InstanceLocation.ToString().TrimStart('/').Split('/', StringSplitOptions.RemoveEmptyEntries)
                .Select(p => p.Replace("~1", "/", StringComparison.Ordinal).Replace("~0", "~", StringComparison.Ordinal)));
            foreach (var (keyword, message) in detail.Errors!)
            {
                if (keyword is "if" or "then" or "else" or "allOf" or "anyOf" or "properties")
                {
                    continue; // summaries of nested failures, which are reported themselves
                }

                var paths = keyword == "required"
                    ? Quoted().Matches(message).Select(m => Join(basePath, m.Groups[1].Value))
                    : [basePath];
                foreach (var path in paths)
                {
                    errors[path] = [.. errors.GetValueOrDefault(path, []), Describe(keyword, message)];
                }
            }
        }

        if (errors.Count == 0)
        {
            errors[""] = ["The data does not match the form."];
        }

        return errors;
    }

    private static string Join(string basePath, string property) => string.IsNullOrEmpty(basePath) ? property : $"{basePath}/{property}";

    private static string Describe(string keyword, string message) => keyword switch
    {
        "required" => "This field is required.",
        "minLength" => "The value is too short.",
        "maxLength" => "The value is too long.",
        "pattern" => "The value has an invalid format.",
        "format" => "The value has an invalid format.",
        "enum" or "const" or "oneOf" => "Choose one of the allowed values.",
        "type" => "The value has the wrong type.",
        "minimum" or "exclusiveMinimum" => "The number is too small.",
        "maximum" or "exclusiveMaximum" => "The number is too big.",
        "maxItems" => "Too many items.",
        "minItems" => "Too few items.",
        _ => message,
    };
}
