using System.Globalization;
using System.Text.RegularExpressions;
using Dsp.Platform.Domain.Localization;

namespace Dsp.Platform.Domain;

/// <summary>
/// A text the reader sees (an error message), translatable in the back office: a key in the Localization "errors"
/// namespace and the English text, with <c>{{name}}</c> placeholders filled from <see cref="Args"/>. The problem response
/// writes it in the reader's language (Accept-Language), falling back to this English text.
/// </summary>
public sealed partial record Message(string Key, string Text, IReadOnlyDictionary<string, string>? Args = null)
{
    public static Message Of(string key, string text, params (string Name, object? Value)[] args) =>
        new(key, text, args.Length == 0 ? null : args.ToDictionary(a => a.Name, a => Convert.ToString(a.Value, CultureInfo.InvariantCulture) ?? string.Empty, StringComparer.Ordinal));

    /// <summary>A text that has no translation key (older messages); shown as it is.</summary>
    public static Message Plain(string text) => new(string.Empty, text);

    /// <summary>The text (or a translation of it) with the placeholders filled in.</summary>
    public string Format(string? template = null)
    {
        var text = template ?? Text;
        return Args is null ? text : Placeholder().Replace(text, m => Args.TryGetValue(m.Groups[1].Value, out var v) ? v : m.Value);
    }

    public override string ToString() => Format();

    [GeneratedRegex(@"\{\{\s*(\w+)\s*\}\}")]
    private static partial Regex Placeholder();
}

/// <summary>Common messages.</summary>
public static class Messages
{
    public static readonly Message CheckFields = new("validation.checkFields", "Some details need to be corrected. Check the fields marked below.");
    public static readonly Message Required = new("validation.required", "This field is required.");

    public static Message TranslationMissing(string language) =>
        Message.Of("validation.translationMissing", "Add the {{language}} text.", ("language", language));

    public static Message TooLong(int max) => Message.Of("validation.tooLong", "Use at most {{max}} characters.", ("max", max));
}

/// <summary>
/// Collects every field error of a request before answering, so the reader sees all problems at once (not one per try).
/// Field paths use the JSON-pointer style the apps map onto fields ("fees/summary/currency", "items/0/name").
/// </summary>
public sealed class FieldErrors
{
    private readonly Dictionary<string, List<Message>> _fields = new(StringComparer.Ordinal);

    public bool Any => _fields.Count > 0;

    /// <summary>The fields that have errors.</summary>
    public IReadOnlyCollection<string> Fields => _fields.Keys;

    public FieldErrors Add(string field, Message message)
    {
        if (!_fields.TryGetValue(field, out var list))
        {
            _fields[field] = list = [];
        }

        list.Add(message);
        return this;
    }

    public FieldErrors Add(string field, string key, string text, params (string Name, object? Value)[] args) => Add(field, Message.Of(key, text, args));

    /// <summary>
    /// A required text in several languages, checked as the forms check it: every required language (Localization →
    /// Languages) must have text ("name/ar"); with no required languages, at least one. Returns whether it passed.
    /// </summary>
    public bool RequireText(string field, LocalizedText? text, IReadOnlyCollection<string>? requiredLanguages)
    {
        var value = text ?? LocalizedText.Empty;
        var required = requiredLanguages ?? [];
        var before = _fields.Count;
        if (required.Count == 0 && value.IsEmpty)
        {
            Add(field, Messages.Required);
        }

        foreach (var language in required.Where(l => string.IsNullOrWhiteSpace(value.Values.GetValueOrDefault(l))))
        {
            Add($"{field}/{language}", value.IsEmpty ? Messages.Required : Messages.TranslationMissing(language));
        }

        return _fields.Count == before;
    }

    /// <summary>Adds the field errors of a validation error (or its description, under <paramref name="field"/>).</summary>
    public FieldErrors Merge(Error error, string field = "")
    {
        if (error.FieldMessages is { Count: > 0 } messages)
        {
            foreach (var (path, list) in messages)
            {
                foreach (var m in list)
                {
                    Add(path, m);
                }
            }
        }
        else if (error.Details is { Count: > 0 } details)
        {
            foreach (var (path, list) in details)
            {
                foreach (var text in list)
                {
                    Add(path, Message.Plain(text));
                }
            }
        }
        else
        {
            Add(field, error.Text ?? Message.Plain(error.Description));
        }

        return this;
    }

    public Error ToError(string code, Message? description = null) =>
        Error.Invalid(code, description ?? Messages.CheckFields, _fields.ToDictionary(f => f.Key, f => f.Value.ToArray(), StringComparer.Ordinal));
}
