using Dsp.Platform.Application.Lists;

namespace Dsp.Localization.Application;

/// <summary>Sortable / filterable fields of localization lists.</summary>
public static class LocalizationLists
{
    public static readonly ListSpec<AdminLanguageDto> Languages = new ListSpec<AdminLanguageDto>()
        .Search((q, text) => q.Where(l => l.Code.Contains(text, StringComparison.OrdinalIgnoreCase) || l.NativeName.Contains(text, StringComparison.OrdinalIgnoreCase)
            || l.EnglishName.Contains(text, StringComparison.OrdinalIgnoreCase)))
        .Sort("sortOrder", l => l.SortOrder)
        .Sort("code", l => l.Code)
        .DefaultSort("sortOrder", "code")
        .FilterBool("isEnabled", l => l.IsEnabled)
        .FilterBool("isRequired", l => l.IsRequired);

    public static readonly ListSpec<TranslationDto> Translations = new ListSpec<TranslationDto>()
        .Search((q, text) => q.Where(t => t.Key.Contains(text, StringComparison.OrdinalIgnoreCase) || t.Values.Values.Values.Any(v => v.Contains(text, StringComparison.OrdinalIgnoreCase))))
        .Sort("key", t => t.Key)
        .Sort("namespace", t => t.Namespace)
        .Sort("updatedAt", t => t.UpdatedAt)
        .DefaultSort("namespace", "key")
        .FilterIn("namespace", t => t.Namespace)
        // f.missing=ar → keys with no Arabic text
        .Filter("missing", (q, values) => q.Where(t => values.Any(lang => !t.Values.Values.ContainsKey(lang) || string.IsNullOrWhiteSpace(t.Values.Values[lang]))))
        .Facet("namespace", t => t.Namespace);

    public static readonly ListSpec<NamespaceStats> Stats = new ListSpec<NamespaceStats>()
        .Search((q, text) => q.Where(s => s.Namespace.Contains(text, StringComparison.OrdinalIgnoreCase)))
        .Sort("namespace", s => s.Namespace)
        .Sort("totalKeys", s => s.TotalKeys)
        .DefaultSort("namespace");
}
