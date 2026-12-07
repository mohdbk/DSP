using System.Collections.Concurrent;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Dsp.Platform.Domain;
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

    /// <returns>Errors by path (in English); empty when valid.</returns>
    public static Dictionary<string, string[]> Validate(string schemaJson, string json) =>
        Check(schemaJson, json) is { Any: true } errors ? errors.ToError("Validation").Details!.ToDictionary(d => d.Key, d => d.Value) : [];

    /// <summary>
    /// Errors by path as translatable messages, each path under <paramref name="prefix"/> ("profile" → "profile/name";
    /// the root itself is the prefix).
    /// </summary>
    public static FieldErrors Check(string schemaJson, string json, string prefix = "")
    {
        var schema = Schemas.GetOrAdd(schemaJson, JsonSchema.FromText);
        var result = schema.Evaluate(JsonNode.Parse(json), Options);
        var errors = new FieldErrors();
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
                    errors.Add(Join(prefix, path), Describe(keyword, message));
                }
            }
        }

        if (!errors.Any)
        {
            errors.Add(prefix, SchemaMessages.Mismatch);
        }

        return errors;
    }

    private static string Join(string basePath, string property) =>
        string.IsNullOrEmpty(basePath) ? property : string.IsNullOrEmpty(property) ? basePath : $"{basePath}/{property}";

    private static Message Describe(string keyword, string message) => keyword switch
    {
        "required" => Messages.Required,
        "minLength" => SchemaMessages.TooShort,
        "maxLength" => SchemaMessages.TooLong,
        "pattern" or "format" => SchemaMessages.Format,
        "enum" or "const" or "oneOf" => SchemaMessages.Choose,
        "type" => SchemaMessages.Type,
        "minimum" or "exclusiveMinimum" => SchemaMessages.TooSmall,
        "maximum" or "exclusiveMaximum" => SchemaMessages.TooBig,
        "maxItems" => SchemaMessages.TooMany,
        "minItems" => SchemaMessages.TooFew,
        _ => Message.Plain(message),
    };
}

/// <summary>Messages in the Localization "errors" namespace (src/Web/locales/errors), translatable in the back office.</summary>
public static class SchemaMessages
{
    public static readonly Message TooShort = new("validation.tooShortValue", "The value is too short.");
    public static readonly Message TooLong = new("validation.tooLongValue", "The value is too long.");
    public static readonly Message Format = new("validation.format", "The value is not in the expected format.");
    public static readonly Message Choose = new("validation.choose", "Choose one of the allowed values.");
    public static readonly Message Type = new("validation.type", "The value has the wrong type.");
    public static readonly Message TooSmall = new("validation.tooSmall", "The number is too small.");
    public static readonly Message TooBig = new("validation.tooBig", "The number is too big.");
    public static readonly Message TooMany = new("validation.tooMany", "Too many items.");
    public static readonly Message TooFew = new("validation.tooFew", "Too few items.");
    public static readonly Message Mismatch = new("validation.mismatch", "The data does not match the form.");
    public static readonly Message NotObject = new("validation.notObject", "The data must be a JSON object.");
    public static readonly Message TooLarge = new("validation.tooLarge", "The data is too large.");
}
