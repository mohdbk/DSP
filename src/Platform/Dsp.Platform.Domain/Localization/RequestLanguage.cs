using System.Globalization;
using System.Text.RegularExpressions;

namespace Dsp.Platform.Domain.Localization;

/// <summary>
/// The language the reader is using (the apps send it as Accept-Language on every call), for choosing which language
/// of a <see cref="LocalizedText"/> to sort by. Falls back to the process culture when no request set one.
/// </summary>
public static partial class RequestLanguage
{
    private static readonly AsyncLocal<string?> Value = new();

    public static string Current => Value.Value ?? CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;

    /// <summary>Takes the first language of an Accept-Language header ("ar", "en-US;q=0.9" → "en"); ignores anything else.</summary>
    public static void Set(string? acceptLanguage)
    {
        var first = acceptLanguage?.Split(',', StringSplitOptions.TrimEntries).FirstOrDefault()?.Split(';')[0].Split('-')[0];
        Value.Value = first is not null && Code().IsMatch(first) ? first.ToLowerInvariant() : null;
    }

    /// <summary>The text in the reader's language (or the next best).</summary>
    public static string Pick(LocalizedText text) => text.Get(Current, "en");

    [GeneratedRegex("^[A-Za-z]{2,3}$")]
    private static partial Regex Code();
}
