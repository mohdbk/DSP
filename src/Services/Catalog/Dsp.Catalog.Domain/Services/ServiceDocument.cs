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
            return Invalid("", ServiceMessages.FieldType(ex.Message));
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
            return Invalid("", ServiceMessages.NotJson(ex.Message));
        }

        var errors = new FieldErrors();
        var code = root["code"]?.GetValue<string>()?.Trim().ToUpperInvariant() ?? string.Empty;
        var slug = root["slug"]?.GetValue<string>()?.Trim().ToLowerInvariant() ?? string.Empty;
        var name = Text(root["name"]) ?? LocalizedText.Empty;
        var summary = Text(root["summary"]) ?? LocalizedText.Empty;
        var topic = root["topic"]?.GetValue<string>()?.Trim().ToLowerInvariant() ?? string.Empty;

        if (!CodePattern().IsMatch(code)) errors.Add("code", ServiceMessages.Code);
        if (!SlugPattern().IsMatch(slug)) errors.Add("slug", ServiceMessages.Slug);
        if (languages.Validate)
        {
            if (name.IsEmpty) errors.Add("name", Messages.Required);
            ValidateLocalizedTexts(root, string.Empty, languages, errors);
        }
        if (topic.Length == 0) errors.Add("topic", ServiceMessages.Topic);

        var feeNode = root["fees"]?["summary"];
        var feeType = Enum.TryParse<FeeType>(feeNode?["type"]?.GetValue<string>(), true, out var ft) ? ft : FeeType.None;
        var feeAmount = feeNode?["amount"]?.GetValue<decimal>() ?? 0m;
        // Empty when the document names none: amounts are then shown in the default currency (Localization settings).
        var currency = feeNode?["currency"]?.GetValue<string>()?.Trim().ToUpperInvariant() ?? string.Empty;
        if (feeAmount < 0) errors.Add("fees/summary/amount", ServiceMessages.FeeNegative);
        else if (feeType != FeeType.None && feeAmount == 0) errors.Add("fees/summary/amount", ServiceMessages.FeeAmount);

        var application = root["application"] as JsonObject;
        var mode = Enum.TryParse<ApplicationMode>(application?["mode"]?.GetValue<string>(), true, out var m) ? m : ApplicationMode.Internal;
        var externalUrl = application?["externalUrl"]?.GetValue<string>();
        var formSchema = application?["form"]?["schema"] as JsonObject;
        if (mode == ApplicationMode.External && !Uri.TryCreate(externalUrl, UriKind.Absolute, out _))
            errors.Add("application/externalUrl", ServiceMessages.ExternalUrl);
        if (mode == ApplicationMode.Internal && formSchema is null)
            errors.Add("application/form/schema", ServiceMessages.FormSchema);
        if (mode == ApplicationMode.Internal && languages.Validate)
            ValidateRules(application?["rules"], formSchema, errors);

        if (errors.Any)
        {
            return errors.ToError("Catalog.InvalidDocument");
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
    private static void ValidateRules(JsonNode? node, JsonObject? formSchema, FieldErrors errors)
    {
        if (node is null)
        {
            return;
        }

        if (node is not JsonArray rules)
        {
            errors.Add("application/rules", ServiceMessages.RulesList);
            return;
        }

        if (rules.Count > FieldRules.MaxRules)
        {
            errors.Add("application/rules", ServiceMessages.MaxRules(FieldRules.MaxRules));
        }

        var fields = ConditionData.SchemaPaths(formSchema);
        for (var i = 0; i < rules.Count; i++)
        {
            var path = $"application/rules/{i}";
            if (rules[i] is not JsonObject rule)
            {
                errors.Add(path, ServiceMessages.RuleObject);
                continue;
            }

            if (Text(rule["message"]) is not { IsEmpty: false })
            {
                errors.Add($"{path}/message", ServiceMessages.RuleMessage);
            }

            if (rule["match"] is { } match && !Parses<ConditionMatch>(match))
            {
                errors.Add($"{path}/match", ServiceMessages.RuleMatch);
            }

            if (rule["conditions"] is not JsonArray conditions || conditions.Count == 0)
            {
                errors.Add($"{path}/conditions", ServiceMessages.RuleCondition);
                continue;
            }

            if (conditions.Count > FieldRules.MaxConditions)
            {
                errors.Add($"{path}/conditions", ServiceMessages.MaxConditions(FieldRules.MaxConditions));
            }

            for (var j = 0; j < conditions.Count; j++)
            {
                var at = $"{path}/conditions/{j}";
                var condition = conditions[j] as JsonObject;
                var field = condition?["field"] is JsonValue f && f.TryGetValue<string>(out var text) ? text.Trim() : string.Empty;
                if (field.Length == 0)
                {
                    errors.Add($"{at}/field", ServiceMessages.RuleField);
                }
                else if (!fields.Contains(field))
                {
                    errors.Add($"{at}/field", ServiceMessages.NoField(field));
                }

                if (condition?["operator"] is not { } op || !Parses<ConditionOperator>(op))
                {
                    errors.Add($"{at}/operator", ServiceMessages.RuleOperator);
                }
                else if (op.Deserialize<ConditionOperator>() is not (ConditionOperator.IsSet or ConditionOperator.IsNotSet)
                    && (condition["value"] is not JsonValue v || !v.TryGetValue<string>(out var value) || string.IsNullOrWhiteSpace(value)))
                {
                    errors.Add($"{at}/value", ServiceMessages.RuleValue);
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
    private static void ValidateLocalizedTexts(JsonNode? node, string path, ContentLanguages languages, FieldErrors errors)
    {
        switch (node)
        {
            case JsonObject o when IsLocalizedObject(o, languages.Supported):
                var text = LocalizedText.From(o.Select(p => new KeyValuePair<string, string>(p.Key, p.Value!.GetValue<string>())));
                if (!text.IsEmpty)
                {
                    foreach (var missing in text.MissingLanguages(languages.Required))
                    {
                        errors.Add($"{path}/{missing}".TrimStart('/'), Messages.TranslationMissing(missing));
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

    private static Error Invalid(string path, Message message) => Error.Invalid("Catalog.InvalidDocument", path, message);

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

/// <summary>Messages in the Localization "errors" namespace (src/Web/locales/errors), translatable in the back office.</summary>
public static class ServiceMessages
{
    public static readonly Message Code = new("service.code", "Use 3 to 50 capital letters, digits and dashes.");
    public static readonly Message Slug = new("service.slug", "Use 3 to 100 lower-case letters, digits and dashes, such as \"trade-licence\".");
    public static readonly Message Topic = new("service.topic", "Choose a topic.");
    public static readonly Message FeeAmount = new("service.feeAmount", "Enter the fee amount.");
    public static readonly Message FeeNegative = new("service.feeNegative", "The fee cannot be less than zero.");
    public static readonly Message FeeCurrency = new("service.feeCurrency", "Choose the currency of the fee.");
    public static readonly Message ExternalUrl = new("service.externalUrl", "Enter the full address of the external service, starting with https://.");
    public static readonly Message FormSchema = new("service.formSchema", "Add the application form.");
    public static readonly Message FormObject = new("service.formObject", "The form must describe an object (\"type\": \"object\").");
    public static readonly Message CodeFixed = new("service.codeFixed", "The service code cannot change after the service is published.");
    public static readonly Message RulesList = new("service.rulesList", "Rules must be a list.");
    public static readonly Message RuleObject = new("service.ruleObject", "Each rule must be an object.");
    public static readonly Message RuleMessage = new("service.ruleMessage", "Write the message the applicant sees.");
    public static readonly Message RuleMatch = new("service.ruleMatch", "Choose whether all or any of the conditions must be met.");
    public static readonly Message RuleCondition = new("service.ruleCondition", "Add at least one condition.");
    public static readonly Message RuleField = new("service.ruleField", "Choose a form field.");
    public static readonly Message RuleOperator = new("service.ruleOperator", "Choose a comparison.");
    public static readonly Message RuleValue = new("service.ruleValue", "Enter the value to compare with.");
    public static readonly Message ProcessingTime = new("service.processingTime", "Give the processing time as a number and a unit. The note can explain the rest.");
    public static readonly Message FeeLabel = new("service.feeLabel", "The label repeats the amount. Describe what the fee is for; the amount is shown separately.");
    public static readonly Message WorkflowOff = new("service.workflowOff", "This workflow is turned off. Turn it on in the Service Studio or choose another workflow.");
    public static readonly Message WorkflowUnknown = new("service.workflowUnknown", "This workflow does not exist or has not been published in the Service Studio.");

    public static Message FieldType(string detail) => Message.Of("service.fieldType", "A field has a value of the wrong type: {{detail}}", ("detail", detail));

    public static Message NotJson(string detail) => Message.Of("service.notJson", "The document is not valid JSON: {{detail}}", ("detail", detail));

    public static Message BadSchema(string detail) => Message.Of("service.badSchema", "The form is not a valid JSON Schema: {{detail}}", ("detail", detail));

    public static Message MaxRules(int max) => Message.Of("service.maxRules", "Use at most {{max}} rules.", ("max", max));

    public static Message MaxConditions(int max) => Message.Of("service.maxConditions", "Use at most {{max}} conditions in a rule.", ("max", max));

    public static Message NoField(string field) => Message.Of("service.noField", "The form has no field \"{{field}}\".", ("field", field));

    public static Message UnknownTopic(string topic) => Message.Of("service.unknownTopic", "The topic \"{{topic}}\" does not exist.", ("topic", topic));

    public static Message NotInList(string list, string codes) =>
        Message.Of("service.notInList", "Not active in the \"{{list}}\" reference list: {{codes}}.", ("list", list), ("codes", codes));

    public static Message CurrencyOff(string code, string enabled) =>
        Message.Of("service.currencyOff", "{{code}} is not an enabled currency. Enabled: {{enabled}}.", ("code", code), ("enabled", enabled));

    public static Message DocumentName(int max) =>
        Message.Of("service.documentName", "Keep the name short (one line, at most {{max}} characters). Put the rest in Details.", ("max", max));
}
