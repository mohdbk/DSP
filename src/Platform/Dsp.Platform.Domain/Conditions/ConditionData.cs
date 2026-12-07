using System.Text.Json;
using System.Text.Json.Nodes;

namespace Dsp.Platform.Domain.Conditions;

/// <summary>Reads the values conditions test from application data (a JSON object).</summary>
public static class ConditionData
{
    /// <summary>The value at a slash-separated path of a JSON document (e.g. "renewal/years"): a list, a single value as text, or missing.</summary>
    public static ConditionValue ValueAt(string? json, string path) =>
        string.IsNullOrWhiteSpace(json) ? ConditionValue.Missing : ValueAt(JsonNode.Parse(json), path);

    /// <inheritdoc cref="ValueAt(string?, string)"/>
    public static ConditionValue ValueAt(JsonNode? root, string path)
    {
        var node = root;
        foreach (var segment in path.Split('/'))
        {
            node = node is JsonObject obj && obj.TryGetPropertyValue(segment, out var next) ? next : null;
        }

        return node switch
        {
            null => ConditionValue.Missing,
            JsonArray array => new ConditionValue(null, [.. array.Where(i => i is not null).Select(i => i is JsonValue v ? Text(v) : i!.ToJsonString())]),
            JsonValue value => new ConditionValue(Text(value)),
            _ => new ConditionValue(node.ToJsonString()),
        };

        static string Text(JsonValue v) => v.GetValueKind() switch
        {
            JsonValueKind.String => v.GetValue<string>(),
            JsonValueKind.True => "true",
            JsonValueKind.False => "false",
            _ => v.ToJsonString(),
        };
    }

    /// <summary>
    /// The field paths a JSON Schema form defines (slash-separated, e.g. "renewal/years"), including fields that only
    /// appear under a condition (allOf / anyOf / oneOf / if-then-else / dependencies).
    /// </summary>
    public static IReadOnlySet<string> SchemaPaths(JsonNode? schema)
    {
        var paths = new HashSet<string>(StringComparer.Ordinal);
        Visit(schema, string.Empty);
        return paths;

        void Visit(JsonNode? node, string prefix)
        {
            if (node is not JsonObject o)
            {
                return;
            }

            if (o["properties"] is JsonObject properties)
            {
                foreach (var (key, child) in properties)
                {
                    var path = prefix.Length == 0 ? key : $"{prefix}/{key}";
                    paths.Add(path);
                    Visit(child, path);
                }
            }

            foreach (var key in new[] { "allOf", "anyOf", "oneOf" })
            {
                if (o[key] is JsonArray subs)
                {
                    foreach (var sub in subs)
                    {
                        Visit(sub, prefix);
                    }
                }
            }

            foreach (var key in new[] { "if", "then", "else" })
            {
                Visit(o[key], prefix);
            }

            if (o["dependencies"] is JsonObject dependencies)
            {
                foreach (var (_, sub) in dependencies)
                {
                    Visit(sub, prefix);
                }
            }
        }
    }
}
