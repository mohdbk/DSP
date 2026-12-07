using System.Text.Json;
using System.Text.RegularExpressions;

namespace Dsp.ArchitectureTests;

/// <summary>
/// Every error message the code names (a key in the Localization "errors" namespace) has its starter text in every seeded
/// language (src/Web/locales/errors/*.json), with the same placeholders, so no reader sees a message fall back to English
/// because a text was forgotten.
/// </summary>
public sealed partial class ErrorTextTests
{
    private static readonly string Root = FindRoot();

    [Fact]
    public void Every_message_key_has_a_text_in_every_language()
    {
        var used = UsedKeys();
        Assert.NotEmpty(used);
        foreach (var (language, texts) in Languages())
        {
            var missing = used.Where(k => !texts.ContainsKey(k)).Order(StringComparer.Ordinal).ToList();
            Assert.True(missing.Count == 0, $"Missing in {language}.json: {string.Join(", ", missing)}");
        }
    }

    [Fact]
    public void Translations_keep_the_placeholders()
    {
        var languages = Languages();
        var english = languages["en"];
        foreach (var (language, texts) in languages.Where(l => l.Key != "en"))
        {
            foreach (var (key, text) in texts)
            {
                Assert.True(english.TryGetValue(key, out var source), $"{language}.json has {key}, which en.json lacks");
                Assert.True(Placeholders(source!).SetEquals(Placeholders(text)), $"{language}.json {key}: placeholders differ from English");
            }
        }
    }

    private static HashSet<string> UsedKeys()
    {
        var keys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var file in Directory.EnumerateFiles(Path.Combine(Root, "src"), "*.cs", SearchOption.AllDirectories))
        {
            if (file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            {
                continue;
            }

            foreach (Match m in KeyUse().Matches(File.ReadAllText(file)))
            {
                keys.Add(m.Groups[1].Value);
            }
        }

        return keys;
    }

    private static Dictionary<string, Dictionary<string, string>> Languages() =>
        Directory.EnumerateFiles(Path.Combine(Root, "src", "Web", "locales", "errors"), "*.json").ToDictionary(
            f => Path.GetFileNameWithoutExtension(f),
            f => JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, string>>>(File.ReadAllText(f))!
                .SelectMany(s => s.Value.Select(t => KeyValuePair.Create($"{s.Key}.{t.Key}", t.Value)))
                .ToDictionary(StringComparer.Ordinal));

    private static HashSet<string> Placeholders(string text) => [.. Placeholder().Matches(text).Select(m => m.Groups[1].Value)];

    private static string FindRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "Dsp.slnx")))
            {
                return dir.FullName;
            }
        }

        throw new InvalidOperationException("Dsp.slnx not found above the test output.");
    }

    // new("key", …), Message.Of("key", …), errors.Add(field, "key", …)
    [GeneratedRegex(@"(?:new\(|Message\.Of\(|[eE]rrors\.Add\([^,()]+, )""([a-zA-Z]+\.[a-zA-Z]+)""")]
    private static partial Regex KeyUse();

    [GeneratedRegex(@"\{\{\s*(\w+)\s*\}\}")]
    private static partial Regex Placeholder();
}
