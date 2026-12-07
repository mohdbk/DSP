using Dsp.Localization.Domain.Languages;
using Dsp.Platform.Domain.Localization;
using Language = Dsp.Localization.Domain.Languages.Language;

namespace Dsp.Localization.Domain.Tests;

public sealed class LanguageTests
{
    private static LanguageDetails Details(bool enabled = true, bool required = true, int order = 1, TextDirection dir = TextDirection.Ltr) =>
        new("Native", "English name", dir, enabled, required, order);

    private static (Language Ar, Language En) Pair()
    {
        var ar = Language.Create("ar", Details(dir: TextDirection.Rtl)).Value;
        var en = Language.Create("en", Details(order: 2)).Value;
        LanguageSet.MakeDefault([ar, en], ar);
        return (ar, en);
    }

    [Theory]
    [InlineData("ar")]
    [InlineData("en")]
    [InlineData("zh-hans")]
    [InlineData("FIL")]
    public void Accepts_language_codes(string code) => Assert.True(Language.Create(code, Details()).IsSuccess);

    [Theory]
    [InlineData("a")]
    [InlineData("english")]
    [InlineData("en_US")]
    public void Rejects_invalid_codes(string code) => Assert.True(Language.Create(code, Details()).IsFailure);

    [Fact]
    public void Required_language_must_be_enabled() =>
        Assert.True(Language.Create("fr", Details(enabled: false, required: true)).IsFailure);

    [Fact]
    public void Exactly_one_default_and_it_is_enabled_and_required()
    {
        var (ar, en) = Pair();
        Assert.True(LanguageSet.Validate([ar, en]).IsSuccess);
        Assert.True(ar.IsDefault && ar.IsEnabled && ar.IsRequired);

        LanguageSet.MakeDefault([ar, en], en);
        Assert.False(ar.IsDefault);
        Assert.True(en.IsDefault);
        Assert.True(LanguageSet.Validate([ar, en]).IsSuccess);
    }

    [Fact]
    public void Default_cannot_be_disabled_unrequired_or_deleted()
    {
        var (ar, _) = Pair();

        Assert.True(ar.Update(Details(enabled: false, required: false)).IsFailure);
        Assert.True(ar.Update(Details(enabled: true, required: false)).IsFailure);
        Assert.True(LanguageSet.CanDelete(ar).IsFailure);
    }

    [Fact]
    public void Disabled_language_cannot_become_default()
    {
        var (ar, _) = Pair();
        var fr = Language.Create("fr", Details(enabled: false, required: false)).Value;

        Assert.True(LanguageSet.MakeDefault([ar, fr], fr).IsFailure);
    }

    [Fact]
    public void Settings_projection_lists_enabled_languages_in_order_with_required_set()
    {
        var (ar, en) = Pair();
        var ur = Language.Create("ur", new LanguageDetails("اردو", "Urdu", TextDirection.Rtl, true, false, 3)).Value;
        var fr = Language.Create("fr", Details(enabled: false, required: false, order: 0)).Value;

        var settings = LanguageSet.ToSettings([fr, ur, en, ar]);

        Assert.Equal("ar", settings.Default);
        Assert.Equal(["ar", "en", "ur"], settings.Supported.Select(l => l.Code));
        Assert.Equal(["ar", "en"], settings.RequiredCodes);
        Assert.Equal(TextDirection.Rtl, settings.Supported.Single(l => l.Code == "ur").Direction);
    }
}
