using System.Text.Json;
using Dsp.Platform.Domain.Localization;

namespace Dsp.Applications.Domain.Tests;

public sealed class LocalizedTextTests
{
    [Fact]
    public void Serialises_as_a_plain_language_map_with_any_languages()
    {
        var text = LocalizedText.Of(("ar", "مرحبا"), ("en", "Hello"), ("ur", "خوش آمدید"));
        var json = JsonSerializer.Serialize(text);

        var map = JsonSerializer.Deserialize<Dictionary<string, string>>(json)!;
        Assert.Equal(new Dictionary<string, string> { ["ar"] = "مرحبا", ["en"] = "Hello", ["ur"] = "خوش آمدید" }, map);
        Assert.Equal(text, JsonSerializer.Deserialize<LocalizedText>(json));
    }

    [Fact]
    public void Falls_back_through_the_configured_order()
    {
        var text = LocalizedText.Of(("ar", "مرحبا"), ("en", "Hello"));

        Assert.Equal("Hello", text.Get("en"));
        Assert.Equal("مرحبا", text.Get("fr", "ar", "en"));
        Assert.Equal("Hello", text.Get("fr", "de", "en"));
    }

    [Fact]
    public void Reports_missing_required_languages_and_ignores_blank_values()
    {
        var text = LocalizedText.Of(("ar", "مرحبا"), ("en", "  "));

        Assert.Equal(["en", "fr"], text.MissingLanguages(["ar", "en", "fr"]));
    }
}
