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
        code = (code ?? string.Empty).Trim().ToLowerInvariant();
        var errors = new FieldErrors();
        if (!CodePattern().IsMatch(code))
        {
            errors.Add("code", LanguageMessages.Code);
        }

        var language = new Language { Id = code };
        var applied = language.Apply(details, errors);
        return applied.IsSuccess ? language : applied.Error;
    }

    /// <summary>Edits names, direction, flags and order. Default-ness is changed only through <see cref="LanguageSet"/>.</summary>
    public Result Update(LanguageDetails details) => Apply(details, new FieldErrors());

    internal void SetDefault(bool isDefault)
    {
        IsDefault = isDefault;
        if (isDefault)
        {
            IsEnabled = true;
            IsRequired = true;
        }
    }

    /// <summary>Checks every field before answering, so all problems are reported at once.</summary>
    private Result Apply(LanguageDetails d, FieldErrors errors)
    {
        if (string.IsNullOrWhiteSpace(d.NativeName))
        {
            errors.Add("nativeName", LanguageMessages.NativeName);
        }

        if (string.IsNullOrWhiteSpace(d.EnglishName))
        {
            errors.Add("englishName", LanguageMessages.EnglishName);
        }

        if (IsDefault && !d.IsEnabled)
        {
            errors.Add("isEnabled", LanguageMessages.DefaultStays);
        }
        else if (IsDefault && !d.IsRequired)
        {
            errors.Add("isRequired", LanguageMessages.DefaultStays);
        }
        else if (d.IsRequired && !d.IsEnabled)
        {
            errors.Add("isEnabled", LanguageMessages.RequiredEnabled);
        }

        if (errors.Any)
        {
            return errors.ToError("Localization.InvalidLanguage");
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
            return LanguageErrors.Invalid("isDefault", LanguageMessages.DefaultEnabled);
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
        Error.Conflict("Localization.DefaultLanguage", LanguageMessages.DefaultStays.Text).Localized(LanguageMessages.DefaultStays);

    public static Error NotFound(string code) => Error.NotFound("Localization.LanguageNotFound", $"Language '{code}' was not found.");

    public static Error Duplicate(string code) => Error.Invalid("Localization.LanguageExists", "code", LanguageMessages.Exists(code));

    public static Error Invalid(string field, Message message) => Error.Invalid("Localization.InvalidLanguage", field, message);
}

/// <summary>Messages in the Localization "errors" namespace (src/Web/locales/errors), translatable in the back office.</summary>
public static class LanguageMessages
{
    public static readonly Message Code = new("language.code", "Use a language code such as \"ar\", \"en\" or \"zh-hans\".");
    public static readonly Message NativeName = new("language.nativeName", "Enter the language's name as its speakers write it.");
    public static readonly Message EnglishName = new("language.englishName", "Enter the language's English name.");
    public static readonly Message RequiredEnabled = new("language.requiredEnabled", "A required language must be enabled.");
    public static readonly Message DefaultEnabled = new("language.defaultEnabled", "Only an enabled language can be the default.");
    public static readonly Message KeepDefault = new("language.keepDefault", "Make another language the default first.");
    public static readonly Message DefaultStays = new("language.defaultStays", "The default language must stay enabled and required, and cannot be deleted. Make another language the default first.");

    public static Message Exists(string code) => Message.Of("language.exists", "{{code}} already exists.", ("code", code));
}
