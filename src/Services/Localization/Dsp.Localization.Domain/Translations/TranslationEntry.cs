using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Dsp.Platform.Domain;
using Dsp.Platform.Domain.Localization;

namespace Dsp.Localization.Domain.Translations;

/// <summary>One translatable text (UI label, message, notification template) identified by namespace + key.</summary>
public sealed partial class TranslationEntry : Entity<long>
{
    private TranslationEntry() { } // EF Core

    public string Namespace { get; private set; } = null!;
    public string Key { get; private set; } = null!;
    public LocalizedText Values { get; private set; } = LocalizedText.Empty;
    public DateTimeOffset UpdatedAt { get; private set; }
    public string UpdatedBy { get; private set; } = null!;

    public static Result<TranslationEntry> Create(string @namespace, string key, LocalizedText values, string actor, DateTimeOffset now)
    {
        if (!NamespacePattern().IsMatch(@namespace))
        {
            return TranslationErrors.Invalid("namespace", "Namespace must be lower-case letters, digits and dashes.");
        }

        if (!KeyPattern().IsMatch(key))
        {
            return TranslationErrors.Invalid("key", "Key may contain letters, digits, '.', '_' and '-' (max 200).");
        }

        return new TranslationEntry { Namespace = @namespace, Key = key, Values = values, UpdatedAt = now, UpdatedBy = actor };
    }

    public void SetValues(LocalizedText values, string actor, DateTimeOffset now) => (Values, UpdatedAt, UpdatedBy) = (values, now, actor);

    /// <summary>Adds languages that are missing without touching existing text (used by seeding/import "add only").</summary>
    public bool AddMissing(LocalizedText values, string actor, DateTimeOffset now)
    {
        var missing = values.Values.Where(v => !Values.Values.ContainsKey(v.Key)).ToList();
        if (missing.Count == 0)
        {
            return false;
        }

        SetValues(LocalizedText.From(Values.Values.Concat(missing)), actor, now);
        return true;
    }

    /// <summary>Sets one language's text, keeping the others.</summary>
    public void SetLanguage(string language, string text, string actor, DateTimeOffset now) =>
        SetValues(LocalizedText.From(Values.Values.Where(v => v.Key != language).Append(new(language, text))), actor, now);

    [GeneratedRegex("^[a-z][a-z0-9-]{1,40}$")]
    private static partial Regex NamespacePattern();

    [GeneratedRegex("^[A-Za-z0-9_.*-]{1,200}$")]
    private static partial Regex KeyPattern();
}

public static class TranslationErrors
{
    public static Error NotFound(string ns, string key) => Error.NotFound("Localization.TranslationNotFound", $"Translation '{ns}/{key}' was not found.");

    public static Error Invalid(string field, string message) =>
        Error.Validation("Localization.InvalidTranslation", message, new Dictionary<string, string[]> { [field] = [message] });
}

/// <summary>Helpers for i18next-style resource files.</summary>
public static class ResourceFormat
{
    /// <summary>Flattens nested JSON objects to dot keys: {"a":{"b":"x"}} → {"a.b":"x"}. Non-string leaves are ignored.</summary>
    public static Dictionary<string, string> Flatten(string json)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        Walk(JsonNode.Parse(json), string.Empty);
        return result;

        void Walk(JsonNode? node, string prefix)
        {
            switch (node)
            {
                case JsonObject o:
                    foreach (var (key, child) in o)
                    {
                        Walk(child, prefix.Length == 0 ? key : $"{prefix}.{key}");
                    }

                    break;
                case JsonValue v when v.GetValueKind() == JsonValueKind.String && prefix.Length > 0:
                    result[prefix] = v.GetValue<string>();
                    break;
            }
        }
    }

    /// <summary>Strong ETag for a flat resource: stable regardless of key order.</summary>
    public static string ETag(IReadOnlyDictionary<string, string> resource)
    {
        var canonical = string.Join('\n', resource.OrderBy(r => r.Key, StringComparer.Ordinal).Select(r => $"{r.Key}\u0001{r.Value}"));
        return $"\"{Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(canonical)))[..32].ToLowerInvariant()}\"";
    }
}
