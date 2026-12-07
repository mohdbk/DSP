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

    public static Result<Currency> Create(string code, CurrencyDetails details)
    {
        code = (code ?? string.Empty).Trim().ToUpperInvariant();
        if (!CodePattern().IsMatch(code))
        {
            return CurrencyErrors.Invalid("code", "Use the three-letter ISO 4217 code, e.g. AED or USD.");
        }

        var currency = new Currency { Id = code };
        var applied = currency.Apply(details);
        return applied.IsSuccess ? currency : applied.Error;
    }

    /// <summary>Edits names, units, decimals, state and order. Default-ness changes only through <see cref="CurrencySet"/>.</summary>
    public Result Update(CurrencyDetails details) => Apply(details);

    internal void SetDefault(bool isDefault)
    {
        IsDefault = isDefault;
        if (isDefault)
        {
            IsEnabled = true;
        }
    }

    private Result Apply(CurrencyDetails d)
    {
        var names = Clean(d.Names);
        if (names.IsEmpty)
        {
            return CurrencyErrors.Invalid("names", "Give the currency's name in at least one language.");
        }

        if (d.Decimals is < 0 or > 3)
        {
            return CurrencyErrors.Invalid("decimals", "Use 0 to 3 decimal places.");
        }

        var symbol = string.IsNullOrWhiteSpace(d.Symbol) ? null : d.Symbol.Trim();
        if (symbol is { Length: > 4 })
        {
            return CurrencyErrors.Invalid("symbol", "Use a short sign of at most 4 characters, or leave it empty.");
        }

        if (IsDefault && !d.IsEnabled)
        {
            return CurrencyErrors.DefaultMustStayEnabled;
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
            return CurrencyErrors.Invalid("isDefault", "Only an enabled currency can be the default.");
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
        Error.Conflict("Localization.DefaultCurrency", "The default currency must stay enabled and cannot be deleted. Make another currency the default first.");

    public static Error NotFound(string code) => Error.NotFound("Localization.CurrencyNotFound", $"Currency '{code}' was not found.");

    public static Error Duplicate(string code) =>
        Error.Validation("Localization.CurrencyExists", $"Currency '{code}' already exists.", new Dictionary<string, string[]> { ["code"] = [$"{code} already exists."] });

    public static Error Invalid(string field, string message) =>
        Error.Validation("Localization.InvalidCurrency", message, new Dictionary<string, string[]> { [field] = [message] });
}
