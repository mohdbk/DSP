namespace Dsp.Platform.Domain.Localization;

public enum TextDirection
{
    Ltr,
    Rtl,
}

public sealed record Language(string Code, string NativeName, string EnglishName, TextDirection Direction);

/// <summary>
/// The platform's languages. Bound from configuration section "Localization" in every service.
/// <see cref="Required"/> languages must be present in all published content.
/// </summary>
public sealed class LanguageSettings
{
    public const string SectionName = "Localization";

    public string Default { get; set; } = "ar";

    /// <summary>Used when configuration lists no languages.</summary>
    public static readonly IReadOnlyList<Language> DefaultLanguages =
    [
        new("ar", "العربية", "Arabic", TextDirection.Rtl),
        new("en", "English", "English", TextDirection.Ltr),
    ];

    /// <summary>Enabled languages (configuration lists replace, never append to, the defaults).</summary>
    public List<Language> Supported { get; set; } = [];

    /// <summary>Empty = every supported language is required.</summary>
    public List<string> Required { get; set; } = [];

    public IReadOnlyList<string> RequiredCodes => Required.Count > 0 ? Required : [.. Supported.Select(l => l.Code)];

    /// <summary>Fallback order when a text is missing in the requested language.</summary>
    public string[] Fallbacks => [Default, .. Supported.Select(l => l.Code).Where(c => c != Default)];

    /// <summary>Applies defaults after configuration binding.</summary>
    public LanguageSettings Normalize()
    {
        if (Supported.Count == 0)
        {
            Supported = [.. DefaultLanguages];
        }

        Default = Default.ToLowerInvariant();
        Supported = [.. Supported.Select(l => l with { Code = l.Code.ToLowerInvariant() })];
        Required = [.. Required.Select(r => r.ToLowerInvariant())];
        return this;
    }

    public bool IsSupported(string code) => Supported.Any(l => string.Equals(l.Code, code, StringComparison.OrdinalIgnoreCase));
}
