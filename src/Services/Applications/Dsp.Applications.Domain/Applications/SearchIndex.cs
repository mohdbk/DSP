using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Dsp.Platform.Domain.Text;

namespace Dsp.Applications.Domain.Applications;

/// <summary>Builds <see cref="SearchEntry"/>s from every leaf of the data plus the reference number and applicant.</summary>
public static class SearchIndex
{
    public const int MaxValueLength = 400;
    public const string ReferencePath = "_reference";
    public const string ApplicantNamePath = "_applicantName";
    public const string EmiratesIdPath = "_emiratesId";

    public static IEnumerable<SearchEntry> Build(ServiceApplication application)
    {
        var excluded = ExcludedPaths(application.Service.FormSchemaJson);

        yield return Text(ReferencePath, application.ReferenceNumber);
        foreach (var name in application.Applicant.Name.Values.Values.Distinct())
        {
            yield return Text(ApplicantNamePath, name);
        }

        if (application.Applicant.EmiratesId is { } eid)
        {
            yield return Text(EmiratesIdPath, eid.Replace("-", string.Empty, StringComparison.Ordinal));
        }

        foreach (var (path, value) in Leaves(JsonNode.Parse(application.Data), string.Empty))
        {
            if (IsExcluded(path, excluded))
            {
                continue;
            }

            yield return Entry(path, value);
        }
    }

    private static SearchEntry Text(string path, string value) => new(path, Truncate(SearchNormalizer.Normalize(value)), null, null);

    private static SearchEntry Entry(string path, JsonValue value)
    {
        var raw = value.GetValueKind() switch
        {
            JsonValueKind.String => value.GetValue<string>(),
            JsonValueKind.True => "true",
            JsonValueKind.False => "false",
            _ => value.ToJsonString(),
        };

        decimal? number = decimal.TryParse(raw, NumberStyles.Number, CultureInfo.InvariantCulture, out var n) ? n : null;
        DateOnly? date = DateOnly.TryParseExact(raw, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : null;
        return new SearchEntry(path, Truncate(SearchNormalizer.Normalize(raw)), number, date);
    }

    private static IEnumerable<(string Path, JsonValue Value)> Leaves(JsonNode? node, string path) => node switch
    {
        JsonObject o => o.SelectMany(p => Leaves(p.Value, Join(path, p.Key))),
        JsonArray a => a.SelectMany((item, i) => Leaves(item, Join(path, i.ToString(CultureInfo.InvariantCulture)))),
        JsonValue v when path.Length > 0 => [(path, v)],
        _ => [],
    };

    /// <summary>
    /// Paths of schema properties marked <c>"x-dsp-searchable": false</c>; array items are written as "*",
    /// e.g. "siblings/*/studentNumber".
    /// </summary>
    private static List<string[]> ExcludedPaths(string schemaJson)
    {
        var result = new List<string[]>();
        Walk(JsonNode.Parse(schemaJson), []);
        return result;

        void Walk(JsonNode? schema, string[] path)
        {
            if (schema is not JsonObject s)
            {
                return;
            }

            if (path.Length > 0 && s["x-dsp-searchable"] is JsonValue flag && flag.GetValueKind() == JsonValueKind.False)
            {
                result.Add(path);
                return;
            }

            if (s["properties"] is JsonObject properties)
            {
                foreach (var (name, child) in properties)
                {
                    Walk(child, [.. path, name]);
                }
            }

            if (s["items"] is JsonObject items)
            {
                Walk(items, [.. path, "*"]);
            }
        }
    }

    /// <summary>True when <paramref name="path"/> is (inside) an excluded property; "*" matches any array index.</summary>
    private static bool IsExcluded(string path, List<string[]> excluded)
    {
        var segments = path.Split('/');
        return excluded.Any(pattern => pattern.Length <= segments.Length
            && pattern.Select((p, i) => p == "*" || p == segments[i]).All(match => match));
    }

    private static string Join(string path, string key) => path.Length == 0 ? key : $"{path}/{key}";

    private static string Truncate(string value) => value.Length <= MaxValueLength ? value : value[..MaxValueLength];
}
