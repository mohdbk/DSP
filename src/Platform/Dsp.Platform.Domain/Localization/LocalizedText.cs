using System.Collections.ObjectModel;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Dsp.Platform.Domain.Localization;

/// <summary>
/// User-facing text in any number of languages, keyed by lower-case language code ("ar", "en", "ur", "fr"…).
/// Serialises as a plain JSON object: <c>{ "ar": "…", "en": "…" }</c>.
/// Which languages are enabled/required is platform configuration (<see cref="LanguageSettings"/>), not code.
/// </summary>
[JsonConverter(typeof(LocalizedTextJsonConverter))]
public sealed class LocalizedText : IEquatable<LocalizedText>
{
    public static readonly LocalizedText Empty = new(new Dictionary<string, string>());

    private readonly ReadOnlyDictionary<string, string> _values;

    private LocalizedText(IDictionary<string, string> values) =>
        _values = new ReadOnlyDictionary<string, string>(
            values.Where(v => !string.IsNullOrWhiteSpace(v.Value))
                  .ToDictionary(v => v.Key.Trim().ToLowerInvariant(), v => v.Value.Trim()));

    public IReadOnlyDictionary<string, string> Values => _values;

    public bool IsEmpty => _values.Count == 0;

    public static LocalizedText From(IEnumerable<KeyValuePair<string, string>> values) =>
        new(values.GroupBy(v => v.Key.Trim().ToLowerInvariant()).ToDictionary(g => g.Key, g => g.Last().Value));

    public static LocalizedText Of(params (string Language, string Text)[] values) =>
        From(values.Select(v => new KeyValuePair<string, string>(v.Language, v.Text)));

    /// <summary>Text in <paramref name="language"/>, else the first fallback that exists, else any value, else "".</summary>
    public string Get(string language, params string[] fallbacks)
    {
        if (_values.TryGetValue(language.ToLowerInvariant(), out var text))
        {
            return text;
        }

        foreach (var fallback in fallbacks)
        {
            if (_values.TryGetValue(fallback.ToLowerInvariant(), out text))
            {
                return text;
            }
        }

        return _values.Values.FirstOrDefault() ?? string.Empty;
    }

    /// <summary>Languages from <paramref name="required"/> that have no text.</summary>
    public IReadOnlyList<string> MissingLanguages(IEnumerable<string> required) =>
        [.. required.Where(l => !_values.ContainsKey(l))];

    public bool Equals(LocalizedText? other) =>
        other is not null && _values.Count == other._values.Count && _values.All(v => other._values.TryGetValue(v.Key, out var o) && o == v.Value);

    public override bool Equals(object? obj) => obj is LocalizedText other && Equals(other);

    public override int GetHashCode() =>
        _values.OrderBy(v => v.Key, StringComparer.Ordinal).Aggregate(0, (h, v) => HashCode.Combine(h, v.Key, v.Value));

    public override string ToString() => string.Join(" | ", _values.Select(v => $"{v.Key}: {v.Value}"));

    public string ToJson() => JsonSerializer.Serialize(_values);

    public static LocalizedText FromJson(string? json) =>
        string.IsNullOrWhiteSpace(json) ? Empty : From(JsonSerializer.Deserialize<Dictionary<string, string>>(json) ?? []);
}

public sealed class LocalizedTextJsonConverter : JsonConverter<LocalizedText>
{
    public override LocalizedText Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Null)
        {
            return LocalizedText.Empty;
        }

        var values = JsonSerializer.Deserialize<Dictionary<string, string?>>(ref reader, options) ?? [];
        return LocalizedText.From(values.Where(v => v.Value is not null).Select(v => new KeyValuePair<string, string>(v.Key, v.Value!)));
    }

    public override void Write(Utf8JsonWriter writer, LocalizedText value, JsonSerializerOptions options)
    {
        writer.WriteStartObject();
        foreach (var (language, text) in value.Values)
        {
            writer.WriteString(language, text);
        }

        writer.WriteEndObject();
    }
}
