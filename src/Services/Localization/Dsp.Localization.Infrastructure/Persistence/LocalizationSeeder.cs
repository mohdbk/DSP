using System.Reflection;
using System.Text.Json;
using Dsp.Localization.Domain.Currencies;
using Dsp.Localization.Domain.Languages;
using Dsp.Localization.Domain.Translations;
using Dsp.Platform.Domain.Localization;
using Microsoft.EntityFrameworkCore;
using Language = Dsp.Localization.Domain.Languages.Language;

namespace Dsp.Localization.Infrastructure.Persistence;

/// <summary>
/// Idempotent seeding — adds what is missing and refreshes UI text nobody has edited (UpdatedBy "seed"), never
/// overwrites administrators' edits:
/// languages (ar default, en), UI text from the embedded frontend locale files
/// (<c>src/Web/locales/{namespace}/{lang}.json</c>, nested or flat), and notification templates (<c>Seed/notifications.json</c>).
/// </summary>
public static class LocalizationSeeder
{
    private const string Actor = "seed";

    public static async Task SeedAsync(LocalizationDbContext db, CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;

        if (!await db.Languages.AnyAsync(cancellationToken))
        {
            var ar = Language.Create("ar", new LanguageDetails("عربي", "Arabic", TextDirection.Rtl, true, true, 1)).Value;
            var en = Language.Create("en", new LanguageDetails("English", "English", TextDirection.Ltr, true, true, 2)).Value;
            LanguageSet.MakeDefault([ar, en], ar);
            db.Languages.AddRange(ar, en);
        }

        if (!await db.Currencies.AnyAsync(cancellationToken))
        {
            // AEGOV currency pattern: "AED 1,500" / "1,500 درهم".
            var aed = Currency.Create("AED", new CurrencyDetails(
                LocalizedText.Of(("en", "UAE dirham"), ("ar", "درهم إماراتي")),
                LocalizedText.Of(("en", "AED"), ("ar", "درهم")),
                Decimals: 2, IsEnabled: true, SortOrder: 1, Symbol: "\u20C3")).Value; // the UAE dirham sign
            CurrencySet.MakeDefault([aed], aed);
            db.Currencies.Add(aed);
        }

        // namespace → key → language → text
        var seed = new Dictionary<string, Dictionary<string, Dictionary<string, string>>>(StringComparer.Ordinal);
        var assembly = Assembly.GetExecutingAssembly();

        foreach (var resource in assembly.GetManifestResourceNames().Where(n => n.Contains(".Seed.locales.", StringComparison.Ordinal) && n.EndsWith(".json", StringComparison.Ordinal)))
        {
            // "...Seed.locales.{namespace}.{lang}.json"
            var parts = resource[(resource.IndexOf(".Seed.locales.", StringComparison.Ordinal) + ".Seed.locales.".Length)..].Split('.');
            if (parts.Length != 3)
            {
                continue;
            }

            var (ns, lang) = (parts[0].ToLowerInvariant(), parts[1].ToLowerInvariant());
            foreach (var (key, text) in ResourceFormat.Flatten(Read(assembly, resource)))
            {
                Add(seed, ns, key, lang, text);
            }
        }

        var templates = assembly.GetManifestResourceNames().Single(n => n.EndsWith(".Seed.notifications.json", StringComparison.Ordinal));
        foreach (var (key, values) in JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, string>>>(Read(assembly, templates))!)
        {
            foreach (var (lang, text) in values)
            {
                Add(seed, "notifications", key, lang, text);
            }
        }

        var existing = await db.Translations.ToDictionaryAsync(t => (t.Namespace, t.Key), cancellationToken);
        foreach (var (ns, keys) in seed)
        {
            foreach (var (key, values) in keys)
            {
                var text = LocalizedText.From(values);
                if (existing.TryGetValue((ns, key), out var entry))
                {
                    if (entry.UpdatedBy == Actor)
                    {
                        // Never edited in the back office: follow the text shipped with the code (renamed labels, fixes).
                        if (!entry.Values.Equals(text))
                        {
                            entry.SetValues(text, Actor, now);
                        }
                    }
                    else
                    {
                        // Edited by someone: only add languages it lacks, and keep them as its author so later seeding
                        // still leaves the edit alone.
                        entry.AddMissing(text, entry.UpdatedBy, now);
                    }
                }
                else if (TranslationEntry.Create(ns, key, text, Actor, now) is { IsSuccess: true } created)
                {
                    db.Translations.Add(created.Value);
                }
            }
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    private static void Add(Dictionary<string, Dictionary<string, Dictionary<string, string>>> seed, string ns, string key, string lang, string text)
    {
        if (!seed.TryGetValue(ns, out var keys))
        {
            seed[ns] = keys = new(StringComparer.Ordinal);
        }

        if (!keys.TryGetValue(key, out var values))
        {
            keys[key] = values = new(StringComparer.Ordinal);
        }

        values[lang] = text;
    }

    private static string Read(Assembly assembly, string resource)
    {
        using var reader = new StreamReader(assembly.GetManifestResourceStream(resource)!);
        return reader.ReadToEnd();
    }
}
