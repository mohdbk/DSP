using Dsp.Localization.Domain.Currencies;
using Dsp.Platform.Domain.Localization;

namespace Dsp.Localization.Domain.Tests;

public class CurrencyTests
{
    private static CurrencyDetails Details(bool enabled = true, int decimals = 2, string unitEn = "AED") =>
        new(LocalizedText.Of(("en", "UAE dirham"), ("ar", "درهم إماراتي")), LocalizedText.Of(("en", unitEn), ("ar", " ")), decimals, enabled, 1);

    [Fact]
    public void Codes_are_three_letters_and_stored_upper_case()
    {
        Assert.Equal("AED", Currency.Create(" aed ", Details()).Value.Code);
        Assert.True(Currency.Create("AE", Details()).IsFailure);
        Assert.True(Currency.Create("AED1", Details()).IsFailure);
    }

    [Fact]
    public void Blank_unit_texts_are_dropped_and_names_are_required()
    {
        var aed = Currency.Create("AED", Details()).Value;
        Assert.Equal(["en"], aed.Units.Values.Keys);

        var nameless = Currency.Create("USD", Details() with { Names = LocalizedText.Of(("en", "  ")) });
        Assert.True(nameless.IsFailure);
        Assert.Contains("names", nameless.Error.Details!.Keys);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(4)]
    public void Decimals_are_0_to_3(int decimals) =>
        Assert.True(Currency.Create("AED", Details(decimals: decimals)).IsFailure);

    [Fact]
    public void The_default_stays_enabled_and_cannot_be_deleted()
    {
        var aed = Currency.Create("AED", Details()).Value;
        var usd = Currency.Create("USD", Details()).Value;
        Assert.True(CurrencySet.MakeDefault([aed, usd], aed).IsSuccess);

        Assert.True(aed.Update(Details(enabled: false)).IsFailure);
        Assert.True(CurrencySet.CanDelete(aed).IsFailure);
        Assert.True(CurrencySet.CanDelete(usd).IsSuccess);
        Assert.True(CurrencySet.Validate([aed, usd]).IsSuccess);
    }

    [Fact]
    public void Only_an_enabled_currency_can_become_the_default_and_there_is_exactly_one()
    {
        var aed = Currency.Create("AED", Details()).Value;
        var off = Currency.Create("USD", Details(enabled: false)).Value;

        Assert.True(CurrencySet.MakeDefault([aed, off], off).IsFailure);
        Assert.True(CurrencySet.Validate([aed, off]).IsFailure); // none yet

        CurrencySet.MakeDefault([aed, off], aed);
        Assert.True(aed.IsDefault);
        Assert.False(off.IsDefault);
    }

    [Fact]
    public void Reports_every_field_problem_at_once_with_translation_keys()
    {
        var bad = new CurrencyDetails(LocalizedText.Empty, LocalizedText.Empty, 7, true, 1, "TOOLONG");

        var result = Currency.Create("A1", bad);

        Assert.True(result.IsFailure);
        Assert.Equal(["code", "decimals", "names", "symbol"], result.Error.Details!.Keys.Order());
        Assert.Equal("currency.decimals", result.Error.FieldMessages!["decimals"][0].Key);
        Assert.Equal("validation.checkFields", result.Error.Text!.Key);
    }

    [Fact]
    public void Duplicate_names_the_code_in_its_message()
    {
        var error = CurrencyErrors.Duplicate("AED");

        Assert.Equal("AED already exists.", error.Details!["code"][0]);
        Assert.Equal("العملة AED موجودة بالفعل.", error.FieldMessages!["code"][0].Format("العملة {{code}} موجودة بالفعل."));
    }

    [Fact]
    public void The_name_is_required_in_every_required_language()
    {
        string[] required = ["ar", "en"];
        var englishOnly = Details() with { Names = LocalizedText.Of(("en", "UAE dirham")) };

        var missing = Currency.Create("AED", englishOnly, required);
        Assert.Equal(["names/ar"], missing.Error.Details!.Keys);
        Assert.Equal("validation.translationMissing", missing.Error.FieldMessages!["names/ar"][0].Key);

        var empty = Currency.Create("AED", Details() with { Names = LocalizedText.Empty }, required);
        Assert.Equal(["names/ar", "names/en"], empty.Error.Details!.Keys.Order());

        var both = Details() with { Names = LocalizedText.Of(("en", "UAE dirham"), ("ar", "درهم إماراتي")) };
        Assert.True(Currency.Create("AED", both, required).IsSuccess);
    }
}
