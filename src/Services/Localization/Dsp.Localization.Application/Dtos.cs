using Dsp.Localization.Domain.Languages;
using Dsp.Localization.Domain.Translations;
using Dsp.Platform.Domain.Localization;
using Language = Dsp.Localization.Domain.Languages.Language;

namespace Dsp.Localization.Application;

public sealed record PublicLanguageDto(string Code, string NativeName, string EnglishName, string Dir, bool IsRequired);

public sealed record LanguagesDto(string Default, IReadOnlyList<PublicLanguageDto> Languages, IReadOnlyList<string> Required);

public sealed record AdminLanguageDto(string Code, string NativeName, string EnglishName, string Dir, bool IsEnabled, bool IsRequired, bool IsDefault, int SortOrder);

/// <param name="Dir">"ltr" or "rtl".</param>
public sealed record LanguageInput(string? Code, string NativeName, string EnglishName, string Dir, bool IsEnabled, bool IsRequired, bool IsDefault, int SortOrder);

public sealed record TranslationDto(string Namespace, string Key, LocalizedText Values, DateTimeOffset UpdatedAt, string UpdatedBy);


/// <summary>A flat i18next resource with its strong ETag.</summary>
public sealed record ResourceDto(IReadOnlyDictionary<string, string> Values, string ETag);

public sealed record ImportResult(int Added, int Updated, int Unchanged);

public sealed record NamespaceStats(string Namespace, int TotalKeys, IReadOnlyDictionary<string, int> TranslatedByLanguage);

internal static class Mapping
{
    public static string Dir(this TextDirection d) => d == TextDirection.Rtl ? "rtl" : "ltr";

    public static TextDirection ParseDir(string dir) =>
        string.Equals(dir, "rtl", StringComparison.OrdinalIgnoreCase) ? TextDirection.Rtl : TextDirection.Ltr;

    public static AdminLanguageDto ToAdmin(this Language l) =>
        new(l.Code, l.NativeName, l.EnglishName, l.Direction.Dir(), l.IsEnabled, l.IsRequired, l.IsDefault, l.SortOrder);

    public static TranslationDto ToDto(this TranslationEntry e) => new(e.Namespace, e.Key, e.Values, e.UpdatedAt, e.UpdatedBy);

    public static LanguageDetails ToDetails(this LanguageInput i) =>
        new(i.NativeName ?? string.Empty, i.EnglishName ?? string.Empty, ParseDir(i.Dir ?? "ltr"), i.IsEnabled, i.IsRequired, i.SortOrder);
}
