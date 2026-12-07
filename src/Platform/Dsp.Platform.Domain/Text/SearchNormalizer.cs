using System.Globalization;
using System.Text;

namespace Dsp.Platform.Domain.Text;

/// <summary>
/// Normalises text for search so Arabic and English match the way people type:
/// strips diacritics/tatweel, unifies alef/ya/ta-marbuta forms, maps Arabic-Indic digits, lower-cases.
/// Apply the same function to indexed values and to queries.
/// </summary>
public static class SearchNormalizer
{
    public static string Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var builder = new StringBuilder(value.Length);
        foreach (var c in value.Normalize(NormalizationForm.FormD))
        {
            var category = CharUnicodeInfo.GetUnicodeCategory(c);
            if (category == UnicodeCategory.NonSpacingMark || c == 'ـ') // harakat, Latin accents, tatweel
            {
                continue;
            }

            builder.Append(c switch
            {
                'أ' or 'إ' or 'آ' or 'ٱ' => 'ا',
                'ى' => 'ي',
                'ة' => 'ه',
                'ؤ' => 'و',
                'ئ' => 'ي',
                >= '٠' and <= '٩' => (char)('0' + (c - '٠')), // Arabic-Indic digits
                >= '۰' and <= '۹' => (char)('0' + (c - '۰')), // Extended (Persian) digits
                _ => char.ToLowerInvariant(c),
            });
        }

        return string.Join(' ', builder.ToString().Normalize(NormalizationForm.FormC)
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }
}
