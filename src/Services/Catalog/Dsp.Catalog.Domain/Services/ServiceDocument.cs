using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Dsp.Platform.Domain;
using Dsp.Platform.Domain.Conditions;
using Dsp.Platform.Domain.Localization;

namespace Dsp.Catalog.Domain.Services;

public enum FeeType
{
    None,
    Fixed,
    From,
}

public enum ApplicationMode
{
    Internal,
    External,
}

/// <summary>
/// The full service definition as a JSON document (see docs/api-contract.md §1.1). The domain only understands the
/// "header" fields it needs for rules and projections; everything else is opaque content for the portal.
/// </summary>
public sealed partial record ServiceDocument
{
    private ServiceDocument(string json, ServiceDocumentHeader header) => (Json, Header) = (json, header);

    public string Json { get; }
    public ServiceDocumentHeader Header { get; }

    /// <summary>Parses and validates a document. Every localised text must be empty or complete in all <paramref name="languages"/>' required languages.</summary>
    public static Result<ServiceDocument> Parse(string json, ContentLanguages languages)
    {
        try
        {
            return ParseCore(json, languages);
        }
        catch (Exception ex) when (ex is InvalidOperationException or FormatException)
        {
            return Invalid("", $"A field has an unexpected type: {ex.Message}");
        }
    }

    /// <summary>Re-hydrates a stored document without validation (it was validated when saved).</summary>
    public static ServiceDocument Load(string json) => ParseCore(json, ContentLanguages.None).Value;

    private static Result<ServiceDocument> ParseCore(string json, ContentLanguages languages)
    {
        JsonObject root;
        try
        {
            root = JsonNode.Parse(json) as JsonObject ?? throw new JsonException("The document must be a JSON object.");
        }
        catch (JsonException ex)
        {
            return Invalid("", $"The document is not valid JSON: {ex.Message}");
        }

        var errors = new Dictionary<string, string[]>();
        var code = root["code"]?.GetValue<string>()?.Trim().ToUpperInvariant() ?? string.Empty;
        var slug = root["slug"]?.GetValue<string>()?.Trim().ToLowerInvariant() ?? string.Empty;
        var name = Text(root["name"]) ?? LocalizedText.Empty;
        var summary = Text(root["summary"]) ?? LocalizedText.Empty;
        var topic = root["topic"]?.GetValue<string>()?.Trim().ToLowerInvariant() ?? string.Empty;

        if (!CodePattern().IsMatch(code)) errors["code"] = ["Code must be 3-50 characters: letters, digits and dashes."];
        if (!SlugPattern().IsMatch(slug)) errors["slug"] = ["Slug must be lower-case kebab-case (3-100 characters)."];
        if (languages.Validate)
        {
            if (name.IsEmpty) errors["name"] = ["Name is required."];
            ValidateLocalizedTexts(root, string.Empty, languages, errors);
        }
        if (topic.Length == 0) errors["topic"] = ["Topic is required."];

        var feeNode = root["fees"]?["summary"];
        var feeType = Enum.TryParse<FeeType>(feeNode?["type"]?.GetValue<string>(), true, out var ft) ? ft : FeeType.None;
        var feeAmount = feeNode?["amount"]?.GetValue<decimal>() ?? 0m;
        // Empty when the document names none: amounts are then shown in the default currency (Localization settings).
        var currency = feeNode?["currency"]?.GetValue<string>()?.Trim().ToUpperInvariant() ?? string.Empty;
        if (feeType != FeeType.None && feeAmount <= 0) errors["fees/summary/amount"] = ["A fee amount is required for fixed/from fees."];
        if (feeAmount < 0) errors["fees/summary/amount"] = ["Fees cannot be negative."];

        var application = root["application"] as JsonObject;
        var mode = Enum.TryParse<ApplicationMode>(application?["mode"]?.GetValue<string>(), true, out var m) ? m : ApplicationMode.Internal;
        var externalUrl = application?["externalUrl"]?.GetValue<string>();
        var formSchema = application?["form"]?["schema"] as JsonObject;
        if (mode == ApplicationMode.External && !Uri.TryCreate(externalUrl, UriKind.Absolute, out _))
            errors["application/externalUrl"] = ["External services need an absolute externalUrl."];
        if (mode == ApplicationMode.Internal && formSchema is null)
            errors["application/form/schema"] = ["Internal services need a JSON Schema for the application form."];
        if (mode == ApplicationMode.Internal && languages.Validate)
            ValidateRules(application?["rules"], formSchema, errors);

        if (errors.Count > 0)
        {
            return Error.Validation("Catalog.InvalidDocument", "The service document is invalid.", errors);
        }

        var header = new ServiceDocumentHeader(
            code, slug, name, summary, topic,
            [.. (root["audiences"] as JsonArray ?? []).Select(a => a!.GetValue<string>())],
            feeType, feeType == FeeType.None ? 0 : feeAmount, currency,
            root["isMostRequested"]?.GetValue<bool>() ?? false,
            root["icon"]?.GetValue<string>(),
            mode,
            application?["workflow"]?["definitionId"]?.GetValue<string>(),
            formSchema?.ToJsonString(),
            string.Equals(root["visibility"]?.GetValue<string>(), "hidden", StringComparison.OrdinalIgnoreCase));

        return new ServiceDocument(root.ToJsonString(), header);
    }

    /// <summary>
    /// The terms an application must meet before it can be submitted (<c>application.rules</c>): each rule tests fields
    /// of this service's own form and carries the message the citizen sees when it is not met.
    /// </summary>
    private static void ValidateRules(JsonNode? node, JsonObject? formSchema, Dictionary<string, string[]> errors)
    {
        if (node is null)
        {
            return;
        }

        if (node is not JsonArray rules)
        {
            errors["application/rules"] = ["Rules must be a list."];
            return;
        }

        if (rules.Count > FieldRules.MaxRules)
        {
            errors["application/rules"] = [$"At most {FieldRules.MaxRules} rules."];
        }

        var fields = ConditionData.SchemaPaths(formSchema);
        for (var i = 0; i < rules.Count; i++)
        {
            var path = $"application/rules/{i}";
            if (rules[i] is not JsonObject rule)
            {
                errors[path] = ["A rule must be an object."];
                continue;
            }

            if (Text(rule["message"]) is not { IsEmpty: false })
            {
                errors[$"{path}/message"] = ["A message for the applicant is required."];
            }

            if (rule["match"] is { } match && !Parses<ConditionMatch>(match))
            {
                errors[$"{path}/match"] = ["Match must be \"all\" or \"any\"."];
            }

            if (rule["conditions"] is not JsonArray conditions || conditions.Count == 0)
            {
                errors[$"{path}/conditions"] = ["A rule needs at least one condition."];
                continue;
            }

            if (conditions.Count > FieldRules.MaxConditions)
            {
                errors[$"{path}/conditions"] = [$"At most {FieldRules.MaxConditions} conditions per rule."];
            }

            for (var j = 0; j < conditions.Count; j++)
            {
                var at = $"{path}/conditions/{j}";
                var condition = conditions[j] as JsonObject;
                var field = condition?["field"] is JsonValue f && f.TryGetValue<string>(out var text) ? text.Trim() : string.Empty;
                if (field.Length == 0)
                {
                    errors[$"{at}/field"] = ["Choose a form field."];
                }
                else if (!fields.Contains(field))
                {
                    errors[$"{at}/field"] = [$"The form has no field '{field}'."];
                }

                if (condition?["operator"] is not { } op || !Parses<ConditionOperator>(op))
                {
                    errors[$"{at}/operator"] = ["Choose a comparison."];
                }
                else if (op.Deserialize<ConditionOperator>() is not (ConditionOperator.IsSet or ConditionOperator.IsNotSet)
                    && (condition["value"] is not JsonValue v || !v.TryGetValue<string>(out var value) || string.IsNullOrWhiteSpace(value)))
                {
                    errors[$"{at}/value"] = ["A value to compare with is required."];
                }
            }
        }

        static bool Parses<T>(JsonNode node)
        {
            try
            {
                node.Deserialize<T>();
                return true;
            }
            catch (JsonException)
            {
                return false;
            }
        }
    }

    /// <summary>All human-readable strings in the document except the form/workflow definition (for catalogue search).</summary>
    public IEnumerable<string> SearchableText()
    {
        var root = JsonNode.Parse(Json)!.AsObject();
        root.Remove("application");
        return Strings(root);

        static IEnumerable<string> Strings(JsonNode? node) => node switch
        {
            JsonObject o => o.SelectMany(p => Strings(p.Value)),
            JsonArray a => a.SelectMany(Strings),
            JsonValue v when v.TryGetValue<string>(out var s) => [s],
            _ => [],
        };
    }

    private static LocalizedText? Text(JsonNode? node) =>
        node is JsonObject o && IsLocalizedObject(o, null)
            ? LocalizedText.From(o.Select(p => new KeyValuePair<string, string>(p.Key, p.Value!.GetValue<string>())))
            : null;

    /// <summary>A JSON object whose keys are language codes and whose values are strings, e.g. { "ar": "…", "en": "…" }.</summary>
    private static bool IsLocalizedObject(JsonObject o, IReadOnlySet<string>? knownLanguages) =>
        o.Count > 0 && o.All(p => p.Value is JsonValue v && v.GetValueKind() == JsonValueKind.String
                                  && (knownLanguages?.Contains(p.Key.ToLowerInvariant()) ?? LanguageCode().IsMatch(p.Key)));

    /// <summary>Every localised text anywhere in the document is either empty or present in all required languages.</summary>
    private static void ValidateLocalizedTexts(JsonNode? node, string path, ContentLanguages languages, Dictionary<string, string[]> errors)
    {
        switch (node)
        {
            case JsonObject o when IsLocalizedObject(o, languages.Supported):
                var text = LocalizedText.From(o.Select(p => new KeyValuePair<string, string>(p.Key, p.Value!.GetValue<string>())));
                if (!text.IsEmpty)
                {
                    foreach (var missing in text.MissingLanguages(languages.Required))
                    {
                        errors[$"{path}/{missing}".TrimStart('/')] = [$"Translation required ({missing})."];
                    }
                }

                break;
            case JsonObject o:
                foreach (var (key, child) in o)
                {
                    ValidateLocalizedTexts(child, $"{path}/{key}", languages, errors);
                }

                break;
            case JsonArray a:
                for (var i = 0; i < a.Count; i++)
                {
                    ValidateLocalizedTexts(a[i], $"{path}/{i}", languages, errors);
                }

                break;
        }
    }

    [GeneratedRegex("^[a-z]{2,3}(-[a-z0-9]{2,8})?$", RegexOptions.IgnoreCase)]
    private static partial Regex LanguageCode();

    private static Error Invalid(string path, string message) =>
        Error.Validation("Catalog.InvalidDocument", message, new Dictionary<string, string[]> { [path] = [message] });

    [GeneratedRegex("^[A-Z0-9-]{3,50}$")]
    private static partial Regex CodePattern();

    [GeneratedRegex("^[a-z0-9]+(-[a-z0-9]+)*$")]
    private static partial Regex SlugPattern();
}

public sealed record ServiceDocumentHeader(
    string Code,
    string Slug,
    LocalizedText Name,
    LocalizedText Summary,
    string Topic,
    IReadOnlyList<string> Audiences,
    FeeType FeeType,
    decimal FeeAmount,
    string Currency,
    bool IsMostRequested,
    string? Icon,
    ApplicationMode ApplicationMode,
    string? WorkflowDefinitionId,
    string? FormSchemaJson,
    bool IsHidden = false);

/// <summary>The languages content must be written in (from platform configuration).</summary>
public sealed record ContentLanguages(IReadOnlySet<string> Supported, IReadOnlyList<string> Required, bool Validate = true)
{
    public static readonly ContentLanguages None = new(new HashSet<string>(), [], Validate: false);

    public static ContentLanguages From(LanguageSettings settings) =>
        new(settings.Supported.Select(l => l.Code).ToHashSet(StringComparer.OrdinalIgnoreCase), settings.RequiredCodes);
}
