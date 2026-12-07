using Dsp.Localization.Domain.Translations;
using Dsp.Platform.Domain.Localization;

namespace Dsp.Localization.Domain.Tests;

public sealed class ResourceFormatTests
{
    [Fact]
    public void Flattens_nested_objects_to_dot_keys_and_keeps_flat_keys()
    {
        var flat = ResourceFormat.Flatten("""{ "nav": { "home": "Home", "apply": { "title": "Apply" } }, "already.flat": "x", "count": 3 }""");

        Assert.Equal("Home", flat["nav.home"]);
        Assert.Equal("Apply", flat["nav.apply.title"]);
        Assert.Equal("x", flat["already.flat"]);
        Assert.False(flat.ContainsKey("count")); // non-string leaves ignored
    }

    [Fact]
    public void ETag_is_stable_regardless_of_key_order_and_changes_with_content()
    {
        var a = new Dictionary<string, string> { ["b"] = "2", ["a"] = "1" };
        var b = new Dictionary<string, string> { ["a"] = "1", ["b"] = "2" };
        var c = new Dictionary<string, string> { ["a"] = "1", ["b"] = "3" };

        Assert.Equal(ResourceFormat.ETag(a), ResourceFormat.ETag(b));
        Assert.NotEqual(ResourceFormat.ETag(a), ResourceFormat.ETag(c));
        Assert.StartsWith("\"", ResourceFormat.ETag(a), StringComparison.Ordinal);
    }

    [Fact]
    public void AddMissing_only_adds_new_languages_and_never_overwrites()
    {
        var entry = TranslationEntry.Create("portal", "nav.home", LocalizedText.Of(("ar", "الرئيسية"), ("en", "Home (edited)")), "admin", DateTimeOffset.UtcNow).Value;

        var changed = entry.AddMissing(LocalizedText.Of(("en", "Home"), ("ur", "ہوم")), "seed", DateTimeOffset.UtcNow);

        Assert.True(changed);
        Assert.Equal("Home (edited)", entry.Values.Get("en"));
        Assert.Equal("ہوم", entry.Values.Get("ur"));
        Assert.False(entry.AddMissing(LocalizedText.Of(("en", "Other")), "seed", DateTimeOffset.UtcNow));
    }

    [Theory]
    [InlineData("Portal", "k")]
    [InlineData("portal", "has space")]
    public void Rejects_invalid_namespace_or_key(string ns, string key) =>
        Assert.True(TranslationEntry.Create(ns, key, LocalizedText.Empty, "a", DateTimeOffset.UtcNow).IsFailure);
}
