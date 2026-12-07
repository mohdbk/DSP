using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Dsp.Platform.Domain;

namespace Dsp.Catalog.Domain.Services;

/// <summary>
/// Keeps service content structured: short document names (details apart), processing time as value + unit, fee labels
/// that don't repeat their amount. <see cref="PublishProblems"/> blocks publishing prose in those fields;
/// <see cref="Normalize"/> cleans migrated documents (OutSystems content packed prose into them).
/// </summary>
public static partial class ServiceContent
{
    public const int MaxDocumentNameLength = 120;

    private static readonly string[] Units = ["hours", "workingHours", "days", "workingDays", "weeks", "months"];

    [GeneratedRegex(@"^\s*\(?\s*(\d+)\s*\)?\s*(working\s+days?|business\s+days?|days?|working\s+hours?|hours?|weeks?|months?)\b", RegexOptions.IgnoreCase)]
    private static partial Regex LeadingDuration();

    [GeneratedRegex(@"^\s*(?:AED|Dhs?\.?|درهم(?:\s+إماراتي)?)?\s*[\d][\d,]*(?:\.\d+)?\s*(?:AED|درهم(?:\s+إماراتي)?)?\s*", RegexOptions.IgnoreCase)]
    private static partial Regex LeadingAmount();

    /// <summary>Field errors that block publishing (paths as in the document, e.g. documentGroups/0/documents/1/name).</summary>
    public static IReadOnlyDictionary<string, string[]> PublishProblems(string json)
    {
        var errors = new Dictionary<string, string[]>();
        if (JsonNode.Parse(json) is not JsonObject root)
        {
            return errors;
        }

        foreach (var (group, g) in Indexed(root["documentGroups"]))
        {
            foreach (var (document, d) in Indexed(group?["documents"]))
            {
                if (Texts(document?["name"]).Any(t => t.Contains('\n') || t.Trim().Length > MaxDocumentNameLength))
                {
                    errors[$"documentGroups/{g}/documents/{d}/name"] = [$"Keep the name short (one line, at most {MaxDocumentNameLength} characters); put the rest in Details."];
                }
            }
        }

        if (root["processingTime"] is JsonObject time && time["value"] is null)
        {
            errors["processingTime/value"] = ["Give the processing time as a number and unit (the note explains the rest)."];
        }

        foreach (var (group, g) in Indexed(root["fees"]?["groups"]))
        {
            foreach (var (item, i) in Indexed(group?["items"]))
            {
                if (item?["amount"] is JsonValue amount && amount.TryGetValue<decimal>(out var value) && Texts(item["label"]).Any(t => RepeatsAmount(t, value)))
                {
                    errors[$"fees/groups/{g}/items/{i}/label"] = ["The label repeats the amount; describe what the fee is for (the amount is shown separately)."];
                }
            }
        }

        return errors;
    }

    /// <summary>Cleans a migrated document in place; returns true when anything changed.</summary>
    public static bool Normalize(JsonObject root)
    {
        var changed = false;
        foreach (var (group, _) in Indexed(root["documentGroups"]))
        {
            foreach (var (document, _) in Indexed(group?["documents"]))
            {
                if (document is not JsonObject doc || doc["name"] is not JsonObject name || !Texts(name).Any(t => t.Contains('\n') || t.Length > MaxDocumentNameLength))
                {
                    continue;
                }

                var shortName = new JsonObject();
                var details = doc["description"] as JsonObject ?? new JsonObject();
                foreach (var (lang, value) in name.ToList())
                {
                    var lines = (value?.GetValue<string>() ?? string.Empty).Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
                    var first = lines.FirstOrDefault()?.TrimEnd(':', '：').Trim() ?? string.Empty;
                    if (first.Length > MaxDocumentNameLength)
                    {
                        first = first[..MaxDocumentNameLength].TrimEnd() + "…";
                    }

                    shortName[lang] = first;
                    var rest = string.Join('\n', lines.Skip(1));
                    if (rest.Length > 0 || lines.FirstOrDefault()?.Length > MaxDocumentNameLength)
                    {
                        details[lang] = (lines.FirstOrDefault()?.Length > MaxDocumentNameLength ? lines[0] + "\n" : string.Empty) + rest;
                    }
                }

                doc["name"] = shortName;
                if (details.Count > 0)
                {
                    // Localised texts must be complete: a language whose name had no list gets the available details
                    // (content is never dropped; administrators can translate it later).
                    var fallback = details.Select(p => p.Value?.GetValue<string>()).FirstOrDefault(v => !string.IsNullOrEmpty(v)) ?? string.Empty;
                    foreach (var lang in shortName.Select(p => p.Key).Where(l => details[l] is null).ToList())
                    {
                        details[lang] = fallback;
                    }

                    doc["description"] = details;
                }

                changed = true;
            }
        }

        if (root["processingTime"] is JsonObject time && time["value"] is null && Texts(time["note"]).FirstOrDefault(t => LeadingDuration().IsMatch(t)) is { } note)
        {
            var match = LeadingDuration().Match(note);
            time["value"] = int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
            var unit = match.Groups[2].Value.ToLowerInvariant();
            time["unit"] = unit.StartsWith("working day", StringComparison.Ordinal) || unit.StartsWith("business", StringComparison.Ordinal) ? "workingDays"
                : unit.StartsWith("working hour", StringComparison.Ordinal) ? "workingHours"
                : unit.StartsWith("hour", StringComparison.Ordinal) ? "hours"
                : unit.StartsWith("week", StringComparison.Ordinal) ? "weeks"
                : unit.StartsWith("month", StringComparison.Ordinal) ? "months"
                : "days";
            changed = true;
        }

        foreach (var (group, _) in Indexed(root["fees"]?["groups"]))
        {
            foreach (var (item, _) in Indexed(group?["items"]))
            {
                if (item is not JsonObject fee || fee["label"] is not JsonObject label || fee["amount"] is not JsonValue amount || !amount.TryGetValue<decimal>(out var value))
                {
                    continue;
                }

                foreach (var (lang, text) in label.ToList())
                {
                    var original = text?.GetValue<string>() ?? string.Empty;
                    if (!RepeatsAmount(original, value))
                    {
                        continue;
                    }

                    var cleaned = LeadingAmount().Replace(original, string.Empty, 1).Trim().Trim('(', ')', '-', '–', ':').Trim();
                    label[lang] = cleaned.Length > 0 ? cleaned : (lang == "ar" ? "رسوم" : "Fee");
                    changed = true;
                }
            }
        }

        return changed;
    }

    private static bool RepeatsAmount(string label, decimal amount)
    {
        var plain = amount.ToString("0.##", CultureInfo.InvariantCulture);
        var grouped = amount.ToString("#,0.##", CultureInfo.InvariantCulture);
        var compact = label.Replace(",", string.Empty, StringComparison.Ordinal);
        return LeadingAmount().Match(label) is { Success: true, Length: > 0 } m && m.Value.Any(char.IsDigit)
            && (compact.Contains(plain, StringComparison.Ordinal) || label.Contains(grouped, StringComparison.Ordinal));
    }

    private static IEnumerable<(JsonNode? Node, int Index)> Indexed(JsonNode? array) =>
        array is JsonArray a ? a.Select((n, i) => (n, i)) : [];

    private static IEnumerable<string> Texts(JsonNode? node) =>
        node is JsonObject o ? o.Select(p => p.Value is JsonValue v && v.TryGetValue<string>(out var s) ? s : null).OfType<string>() : [];
}
