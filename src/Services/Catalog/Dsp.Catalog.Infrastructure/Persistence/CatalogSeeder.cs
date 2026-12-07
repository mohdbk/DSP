using System.Reflection;
using System.Text.Json;
using Dsp.Catalog.Domain.Services;
using Dsp.Catalog.Domain.Topics;
using Dsp.Platform.Domain.Localization;
using Microsoft.EntityFrameworkCore;

namespace Dsp.Catalog.Infrastructure.Persistence;

/// <summary>
/// Seeds topics and published services from embedded JSON (<c>Seed/moet</c>): the ministry's public e-services catalogue
/// (external services until their forms/workflows are designed in the Service Studio).
/// Idempotent: adds missing topics and services (matched by code or slug); never overwrites edits made in the back office.
/// </summary>
public static class CatalogSeeder
{
    public static async Task SeedAsync(CatalogDbContext db, LanguageSettings languages, CancellationToken cancellationToken)
    {
        var contentLanguages = ContentLanguages.From(languages);
        var resources = Assembly.GetExecutingAssembly().GetManifestResourceNames()
            .Where(n => n.Contains(".Seed.", StringComparison.Ordinal) && n.EndsWith(".json", StringComparison.Ordinal))
            .Order(StringComparer.Ordinal)
            .ToList();

        var now = DateTimeOffset.UtcNow;
        var knownTopics = (await db.Topics.Select(t => t.Id).ToListAsync(cancellationToken)).ToHashSet();
        foreach (var name in resources.Where(n => n.EndsWith(".topics.json", StringComparison.Ordinal)))
        {
            using var topics = JsonDocument.Parse(Read(name));
            foreach (var t in topics.RootElement.EnumerateArray())
            {
                var slug = t.GetProperty("slug").GetString()!;
                if (!knownTopics.Add(slug))
                {
                    continue;
                }

                var topicName = JsonSerializer.Deserialize<LocalizedText>(t.GetProperty("name").GetRawText()) ?? LocalizedText.Empty;
                var topic = Topic.Create(slug, topicName,
                    t.TryGetProperty("icon", out var icon) ? icon.GetString() : null,
                    t.TryGetProperty("order", out var order) ? order.GetInt32() : 100,
                    languages.RequiredCodes);
                if (topic.IsFailure)
                {
                    throw new InvalidOperationException($"Seed topic '{slug}' is invalid: {topic.Error.Description}");
                }

                db.Topics.Add(topic.Value);
            }
        }

        var existing = await db.Services.Select(s => new { s.Code, s.Slug }).ToListAsync(cancellationToken);
        var codes = existing.Select(e => e.Code).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var slugs = existing.Select(e => e.Slug).ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var name in resources.Where(n => !n.EndsWith(".topics.json", StringComparison.Ordinal)))
        {
            var original = Read(name);
            var json = System.Text.Json.Nodes.JsonNode.Parse(original)!.AsObject();
            var document = ServiceContent.Normalize(json) && ServiceDocument.Parse(json.ToJsonString(), contentLanguages) is { IsSuccess: true } normalized
                ? normalized
                : ServiceDocument.Parse(original, contentLanguages); // the clean-up never makes a seed unusable
            if (document.IsFailure)
            {
                throw new InvalidOperationException($"Seed document {name} is invalid: {document.Error.Description} " +
                    string.Join("; ", document.Error.Details?.Select(d => $"{d.Key}: {string.Join(", ", d.Value)}") ?? []));
            }

            var header = document.Value.Header;
            if (!knownTopics.Contains(header.Topic))
            {
                throw new InvalidOperationException($"Seed document {name} references unknown topic '{header.Topic}'.");
            }

            if (!codes.Add(header.Code) | !slugs.Add(header.Slug))
            {
                // Already present. Untouched seeded services get cleaned content (a new published version);
                // services edited in the back office belong to their editors and are left alone.
                var current = await db.Services.FirstOrDefaultAsync(s => s.Code == header.Code, cancellationToken);
                if (current is { UpdatedBy: "seed", Draft: null, Published: { } published }
                    && System.Text.Json.Nodes.JsonNode.Parse(published.Document.Json) is System.Text.Json.Nodes.JsonObject stored
                    && ServiceContent.Normalize(stored)
                    && ServiceDocument.Parse(stored.ToJsonString(), contentLanguages) is { IsSuccess: true } cleaned)
                {
                    current.SaveDraft(cleaned.Value, "seed", now);
                    current.Publish("seed", now);
                    current.ClearDomainEvents();
                }

                continue;
            }

            var service = CatalogService.Create(document.Value, "seed", now);
            service.Publish("seed", now);
            service.ClearDomainEvents();
            db.Services.Add(service);
        }

        // Starter search synonyms (only into an empty table; administrators own them afterwards).
        if (!await db.Synonyms.AnyAsync(cancellationToken))
        {
            foreach (var (term, alternatives) in new (string, string[])[]
            {
                ("trademark", ["trade mark", "trade-mark", "علامة تجارية"]),
                ("licence", ["license", "licensing", "رخصة", "ترخيص"]),
                ("commercial agency", ["agency", "agent", "وكالة تجارية"]),
                ("patent", ["براءة اختراع", "invention"]),
                ("certificate", ["certification", "شهادة"]),
            })
            {
                db.Synonyms.Add(Dsp.Catalog.Domain.Search.SearchSynonym.Create(term, alternatives, "seed", now).Value);
            }
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    private static string Read(string resource)
    {
        using var reader = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream(resource)!);
        return reader.ReadToEnd();
    }
}
