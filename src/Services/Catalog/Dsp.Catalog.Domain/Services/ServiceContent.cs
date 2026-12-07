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

        changed |= NormalizeChannels(root);
        changed |= NormalizeApplicantTypes(root);
        return changed;
    }

    /// <summary>Channel codes follow the "application-channels" reference list (lower-case, dashed).</summary>
    private static bool NormalizeChannels(JsonObject root)
    {
        if (root["channels"] is not JsonArray channels)
        {
            return false;
        }

        var changed = false;
        for (var i = 0; i < channels.Count; i++)
        {
            if (channels[i]?.GetValue<string>() is { } code && LegacyChannels.TryGetValue(code, out var renamed))
            {
                channels[i] = renamed;
                changed = true;
            }
        }

        return changed;
    }

    private static readonly Dictionary<string, string> LegacyChannels = new(StringComparer.Ordinal)
    {
        ["smartApp"] = "smart-app",
        ["serviceCentre"] = "service-centre",
    };

    /// <summary>
    /// "Who can apply" moved from free text to codes of the "applicant-types" reference list. Migrated texts that are just
    /// a list of applicant types become codes; texts that also carry conditions keep them as the note
    /// (eligibleApplicants). Unknown texts are left as they are, for an editor to sort out.
    /// </summary>
    private static bool NormalizeApplicantTypes(JsonObject root)
    {
        if (root["applicantTypes"] is JsonArray || root["eligibleApplicants"] is not JsonObject note)
        {
            return false;
        }

        var english = note["en"] is JsonValue value && value.TryGetValue<string>(out var en) ? en : string.Empty;
        if (!MigratedApplicants.TryGetValue(ApplicantKey(english), out var mapped))
        {
            return false;
        }

        root["applicantTypes"] = new JsonArray([.. mapped.Codes.Select(c => (JsonNode)JsonValue.Create(c)!)]);
        if (!mapped.KeepNote)
        {
            root.Remove("eligibleApplicants");
        }

        return true;
    }

    private static string ApplicantKey(string text) =>
        WhiteSpace().Replace(text.Replace('’', '\'').Trim().TrimEnd('.').Trim(), " ").ToLowerInvariant();

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhiteSpace();

    private static (string[] Codes, bool KeepNote) Types(params string[] codes) => (codes, false);

    private static (string[] Codes, bool KeepNote) TypesWithNote(params string[] codes) => (codes, true);

    /// <summary>The "Who can apply" texts of the migrated catalogue (English, normalised) and their applicant types.</summary>
    private static readonly Dictionary<string, (string[] Codes, bool KeepNote)> MigratedApplicants = new(StringComparer.Ordinal)
    {
        ["companies, establishments and individuals"] = Types("companies", "establishments", "individuals"),
        ["companies, establishments and individuals ip agent"] = Types("companies", "establishments", "individuals", "ip-agents"),
        ["companies, institutions and individuals holders of trademarks in the country"] = Types("trademark-owners"),
        ["national corporations and companies"] = Types("national-companies"),
        ["national companies"] = Types("national-companies"),
        ["national companies local accounting firms"] = Types("national-companies", "local-accounting-firms"),
        ["private joint stock companies"] = Types("private-joint-stock-companies"),
        ["private joint stock companies - or agents thereof"] = Types("private-joint-stock-companies", "company-agents"),
        ["individuals and companies"] = Types("individuals", "companies"),
        ["individuals and companies in uae or from abroad"] = TypesWithNote("individuals", "companies"),
        ["natural persons"] = Types("individuals"),
        ["natural person and company"] = Types("individuals", "companies"),
        ["companies"] = Types("companies"),
        ["company"] = Types("companies"),
        ["all companies"] = Types("companies"),
        ["foreign companies"] = Types("foreign-companies"),
        ["uae nationals residents foreign companies"] = Types("uae-nationals", "uae-residents", "foreign-companies", "free-zone-companies"),
        ["uae resident applicants"] = Types("uae-residents"),
        ["uae nationals – owners of small and medium enterprises"] = Types("uae-nationals", "sme-owners"),
        ["all categories"] = Types("everyone"),
        ["all customers"] = Types("everyone"),
        ["users of the ministry's electronic services"] = Types("everyone"),
        ["owners, partners and authorised representatives"] = Types("owners-partners", "authorised-representatives"),
        ["designated non-financial businesses & professions"] = Types("dnfbp"),
        ["any third party (within 90 days from publication date) or concerned party with substantial interest (after 90 days from publication date)"] =
            TypesWithNote("third-parties", "concerned-parties"),
        ["the agent and the principal listed in the commercial agency registration certificate issued by the ministry only"] = TypesWithNote("commercial-agents"),
        ["owners of commercial agencies registered in the moe's commercial agencies registry"] = Types("agency-owners"),
        ["registered ip agent"] = Types("ip-agents"),
        ["pledger or pledgee"] = Types("pledgers-pledgees"),
        ["pledgee or pledger"] = Types("pledgers-pledgees"),
        ["owner, agent or licensee"] = Types("ip-owners", "ip-agents", "ip-licensees"),
        ["chartered accountant / accounting firm / accounting firm branch"] = Types("chartered-accountants", "local-accounting-firms", "foreign-accounting-firm-branches"),
        ["chartered accountants who are professionally licensed to practice the profession"] = Types("chartered-accountants"),
        ["chartered accountant with a professional license"] = Types("chartered-accountants"),
        ["chartered accountants holding a professional license from the ministry"] = Types("chartered-accountants"),
        ["certified public accountants (cpas) - professionally licensed accountants"] = Types("chartered-accountants"),
        ["chartered accountants with a temporarily suspended professional license"] = Types("suspended-chartered-accountants"),
        ["licensed chartered accountants - temporarily suspended"] = Types("suspended-chartered-accountants"),
        ["qualified individuals who wish to obtain a professional license from the ministry of economy and tourism to practice the profession"] =
            Types("professional-licence-applicants"),
        ["local accounting firm with professional license"] = Types("local-accounting-firms"),
        ["local accounting firm"] = Types("local-accounting-firms"),
        ["local accounting firms"] = Types("local-accounting-firms"),
        ["local companies"] = Types("local-accounting-firms"), // the Arabic reads "local accounting offices and firms"
        ["branch of foreign accounting firms holding a professional license"] = Types("foreign-accounting-firm-branches"),
        ["branch of foreign accounting firm"] = Types("foreign-accounting-firm-branches"),
        ["branch of foregin accounting firms"] = Types("foreign-accounting-firm-branches"),
        ["branches of foreign companies to audit accounts"] = Types("foreign-accounting-firm-branches"),
    };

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
