using System.Text.RegularExpressions;
using Dsp.Platform.Domain;
using Dsp.Platform.Domain.Localization;

namespace Dsp.Localization.Domain.Currencies;

/// <summary>
/// A currency amounts can be shown in (service fees, payments). The set is data, managed by administrators next to the
/// languages; the apps format every amount from it. Exactly one currency is the default, used when an amount names none.
/// </summary>
public sealed partial class Currency : AggregateRoot<string>
{
    private Currency() { } // EF Core

    /// <summary>ISO 4217 code, e.g. AED.</summary>
    public string Code => Id;

    /// <summary>Full name per language ("UAE dirham" / "درهم إماراتي"), for lists and screen readers.</summary>
    public LocalizedText Names { get; private set; } = LocalizedText.Empty;

    /// <summary>What is written beside an amount, per language ("AED" / "درهم"); the code where a language has none.</summary>
    public LocalizedText Units { get; private set; } = LocalizedText.Empty;

    /// <summary>
    /// The currency's own sign, shown on screen in place of the unit text (e.g. U+20C3, the UAE dirham sign); null for
    /// none. The unit text stays for screen readers, emails and SMS.
    /// </summary>
    public string? Symbol { get; private set; }

    /// <summary>Decimal places shown for amounts that are not whole (whole amounts show none).</summary>
    public int Decimals { get; private set; }

    public bool IsEnabled { get; private set; }
    public bool IsDefault { get; private set; }
    public int SortOrder { get; private set; }

    /// <param name="requiredLanguages">Languages the name must be given in (the required languages in the settings).</param>
    public static Result<Currency> Create(string code, CurrencyDetails details, IReadOnlyCollection<string>? requiredLanguages = null)
    {
        code = (code ?? string.Empty).Trim().ToUpperInvariant();
        var errors = new FieldErrors();
        if (!CodePattern().IsMatch(code))
        {
            errors.Add("code", CurrencyMessages.Code);
        }

        var currency = new Currency { Id = code };
        var applied = currency.Apply(details, requiredLanguages ?? [], errors);
        return applied.IsSuccess ? currency : applied.Error;
    }

    /// <summary>Edits names, units, decimals, state and order. Default-ness changes only through <see cref="CurrencySet"/>.</summary>
    public Result Update(CurrencyDetails details, IReadOnlyCollection<string>? requiredLanguages = null) =>
        Apply(details, requiredLanguages ?? [], new FieldErrors());

    internal void SetDefault(bool isDefault)
    {
        IsDefault = isDefault;
        if (isDefault)
        {
            IsEnabled = true;
        }
    }

    /// <summary>Checks every field before answering, so all problems are reported at once.</summary>
    private Result Apply(CurrencyDetails d, IReadOnlyCollection<string> requiredLanguages, FieldErrors errors)
    {
        // The name in every required language, like the form; with none required, in at least one.
        var names = Clean(d.Names);
        if (names.IsEmpty && requiredLanguages.Count == 0)
        {
            errors.Add("names", CurrencyMessages.Names);
        }

        foreach (var language in names.MissingLanguages(requiredLanguages))
        {
            errors.Add($"names/{language}", names.IsEmpty ? Messages.Required : Messages.TranslationMissing(language));
        }

        if (d.Decimals is < 0 or > 3)
        {
            errors.Add("decimals", CurrencyMessages.Decimals);
        }

        var symbol = string.IsNullOrWhiteSpace(d.Symbol) ? null : d.Symbol.Trim();
        if (symbol is { Length: > 4 })
        {
            errors.Add("symbol", CurrencyMessages.Symbol);
        }

        if (IsDefault && !d.IsEnabled)
        {
            errors.Add("isEnabled", CurrencyMessages.DefaultStays);
        }

        if (errors.Any)
        {
            return errors.ToError("Localization.InvalidCurrency");
        }

        (Names, Units, Symbol, Decimals, IsEnabled, SortOrder) = (names, Clean(d.Units), symbol, d.Decimals, d.IsEnabled, d.SortOrder);
        return Result.Success();
    }

    private static LocalizedText Clean(LocalizedText? text) =>
        LocalizedText.From((text ?? LocalizedText.Empty).Values
            .Where(v => !string.IsNullOrWhiteSpace(v.Value))
            .Select(v => KeyValuePair.Create(v.Key, v.Value.Trim())));

    [GeneratedRegex("^[A-Z]{3}$")]
    private static partial Regex CodePattern();
}

public sealed record CurrencyDetails(LocalizedText Names, LocalizedText Units, int Decimals, bool IsEnabled, int SortOrder, string? Symbol = null);

/// <summary>Rules across all currencies: exactly one default, which is enabled and cannot be removed.</summary>
public static class CurrencySet
{
    public static Result MakeDefault(IReadOnlyCollection<Currency> all, Currency target)
    {
        if (!target.IsEnabled)
        {
            return CurrencyErrors.Invalid("isDefault", CurrencyMessages.DefaultEnabled);
        }

        foreach (var currency in all)
        {
            currency.SetDefault(currency.Code == target.Code);
        }

        return Result.Success();
    }

    public static Result CanDelete(Currency currency) =>
        currency.IsDefault ? CurrencyErrors.DefaultMustStayEnabled : Result.Success();

    public static Result Validate(IReadOnlyCollection<Currency> all) =>
        all.Count(c => c.IsDefault) == 1
            ? Result.Success()
            : Error.Conflict("Localization.DefaultCurrency", "Exactly one currency must be the default.");
}

public static class CurrencyErrors
{
    public static readonly Error DefaultMustStayEnabled =
        Error.Conflict("Localization.DefaultCurrency", CurrencyMessages.DefaultStays.Text).Localized(CurrencyMessages.DefaultStays);

    public static Error NotFound(string code) => Error.NotFound("Localization.CurrencyNotFound", $"Currency '{code}' was not found.");

    public static Error Duplicate(string code) => Error.Invalid("Localization.CurrencyExists", "code", CurrencyMessages.Exists(code));

    public static Error Invalid(string field, Message message) => Error.Invalid("Localization.InvalidCurrency", field, message);
}

/// <summary>Messages in the Localization "errors" namespace (src/Web/locales/errors), translatable in the back office.</summary>
public static class CurrencyMessages
{
    public static readonly Message Code = new("currency.code", "Use the three-letter ISO 4217 code, e.g. AED or USD.");
    public static readonly Message Names = new("currency.names", "Give the currency's name in at least one language.");
    public static readonly Message Decimals = new("currency.decimals", "Use 0 to 3 decimal places.");
    public static readonly Message Symbol = new("currency.symbol", "Use a short sign of at most 4 characters, or leave it empty.");
    public static readonly Message DefaultEnabled = new("currency.defaultEnabled", "Only an enabled currency can be the default.");
    public static readonly Message KeepDefault = new("currency.keepDefault", "Make another currency the default first.");
    public static readonly Message DefaultStays = new("currency.defaultStays", "The default currency must stay enabled and cannot be deleted. Make another currency the default first.");

    public static Message Exists(string code) => Message.Of("currency.exists", "{{code}} already exists.", ("code", code));
}
