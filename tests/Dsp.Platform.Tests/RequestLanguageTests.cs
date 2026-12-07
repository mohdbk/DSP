using Dsp.Platform.Domain.Localization;

namespace Dsp.Platform.Tests;

public class RequestLanguageTests
{
    [Theory]
    [InlineData("ar", "ar")]
    [InlineData("en-US,en;q=0.9", "en")]
    [InlineData("AR-ae;q=1", "ar")]
    public void Takes_the_first_language(string header, string expected)
    {
        RequestLanguage.Set(header);
        Assert.Equal(expected, RequestLanguage.Current);
    }

    [Fact]
    public void Picks_the_text_in_that_language_and_ignores_junk()
    {
        var name = LocalizedText.Of(("en", "Banking"), ("ar", "المصارف"));
        RequestLanguage.Set("ar");
        Assert.Equal("المصارف", RequestLanguage.Pick(name));

        RequestLanguage.Set("<script>");
        Assert.NotEqual("<script>", RequestLanguage.Current);
        RequestLanguage.Set("fr");
        Assert.Equal("Banking", RequestLanguage.Pick(name)); // no French: English
    }
}
