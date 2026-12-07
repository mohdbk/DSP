using System.Text.RegularExpressions;
using Dsp.Platform.Domain;
using Dsp.Platform.Domain.Localization;

namespace Dsp.Localization.Domain.Languages;

/// <summary>A language the platform can be used in. The set of languages is data, managed by administrators.</summary>
public sealed partial class Language : AggregateRoot<string>
{
    private Language() { } // EF Core

    public string Code => Id;
    public string NativeName { get; private set; } = null!;
    public string EnglishName { get; private set; } = null!;
    public TextDirection Direction { get; private set; }
    public bool IsEnabled { get; private set; }
    public bool IsRequired { get; private set; }
    public bool IsDefault { get; private set; }
    public int SortOrder { get; private set; }

    public static Result<Language> Create(string code, LanguageDetails details)
    {
        code = code.Trim().ToLowerInvariant();
        if (!CodePattern().IsMatch(code))
        {
            return LanguageErrors.Invalid("code", "Use a language code such as \"ar\", \"en\" or \"zh-hans\".");
        }

        var language = new Language { Id = code };
        var applied = language.Apply(details);
        return applied.IsSuccess ? language : applied.Error;
    }

    /// <summary>Edits names, direction, flags and order. Default-ness is changed only through <see cref="LanguageSet"/>.</summary>
    public Result Update(LanguageDetails details) => Apply(details);

    internal void SetDefault(bool isDefault)
    {
        IsDefault = isDefault;
        if (isDefault)
        {
            IsEnabled = true;
            IsRequired = true;
        }
    }

    private Result Apply(LanguageDetails d)
    {
        if (string.IsNullOrWhiteSpace(d.NativeName))
        {
            return LanguageErrors.Invalid("nativeName", "The language's own name is required.");
        }

        if (string.IsNullOrWhiteSpace(d.EnglishName))
        {
            return LanguageErrors.Invalid("englishName", "The English name is required.");
        }

        if (IsDefault && (!d.IsEnabled || !d.IsRequired))
        {
            return LanguageErrors.DefaultMustStayActive;
        }

        if (d.IsRequired && !d.IsEnabled)
        {
            return LanguageErrors.Invalid("isEnabled", "A required language must be enabled.");
        }

        (NativeName, EnglishName, Direction, IsEnabled, IsRequired, SortOrder) =
            (d.NativeName.Trim(), d.EnglishName.Trim(), d.Direction, d.IsEnabled, d.IsRequired, d.SortOrder);
        return Result.Success();
    }

    [GeneratedRegex("^[a-z]{2,3}(-[a-z0-9]{2,8})?$")]
    private static partial Regex CodePattern();
}

public sealed record LanguageDetails(string NativeName, string EnglishName, TextDirection Direction, bool IsEnabled, bool IsRequired, int SortOrder);

/// <summary>Rules that span all languages: exactly one default, which is enabled and required and can't be removed.</summary>
public static class LanguageSet
{
    public static Result MakeDefault(IReadOnlyCollection<Language> all, Language target)
    {
        if (!target.IsEnabled)
        {
            return LanguageErrors.Invalid("isDefault", "Only an enabled language can be the default.");
        }

        foreach (var language in all)
        {
            language.SetDefault(language.Code == target.Code);
        }

        return Result.Success();
    }

    public static Result CanDelete(Language language) =>
        language.IsDefault ? LanguageErrors.DefaultMustStayActive : Result.Success();

    public static Result Validate(IReadOnlyCollection<Language> all) =>
        all.Count(l => l.IsDefault) == 1
            ? Result.Success()
            : Error.Conflict("Localization.DefaultLanguage", "Exactly one language must be the default.");

    /// <summary>Projection used by every service (enabled languages, by sort order).</summary>
    public static LanguageSettings ToSettings(IEnumerable<Language> all)
    {
        var enabled = all.Where(l => l.IsEnabled).OrderBy(l => l.SortOrder).ThenBy(l => l.Code, StringComparer.Ordinal).ToList();
        return new LanguageSettings
        {
            Default = enabled.FirstOrDefault(l => l.IsDefault)?.Code ?? enabled.FirstOrDefault()?.Code ?? "ar",
            Supported = [.. enabled.Select(l => new Dsp.Platform.Domain.Localization.Language(l.Code, l.NativeName, l.EnglishName, l.Direction))],
            Required = [.. enabled.Where(l => l.IsRequired).Select(l => l.Code)],
        }.Normalize();
    }
}

public static class LanguageErrors
{
    public static readonly Error DefaultMustStayActive =
        Error.Conflict("Localization.DefaultLanguage", "The default language must stay enabled and required, and cannot be deleted.");

    public static Error NotFound(string code) => Error.NotFound("Localization.LanguageNotFound", $"Language '{code}' was not found.");

    public static Error Duplicate(string code) => Error.Conflict("Localization.LanguageExists", $"Language '{code}' already exists.");

    public static Error Invalid(string field, string message) =>
        Error.Validation("Localization.InvalidLanguage", message, new Dictionary<string, string[]> { [field] = [message] });
}
