using System.Text.Json.Nodes;
using Dsp.Catalog.Domain.Search;
using Dsp.Catalog.Domain.Services;

namespace Dsp.Catalog.Domain.Tests;

public class ServiceContentTests
{
    private const string Migrated = """
        {
          "processingTime": { "unit": "days", "note": { "en": "(2) months from the date of submitting the application until the legal examination", "ar": "شهران" } },
          "documentGroups": [ { "documents": [ { "code": "REQUIRED-DOCUMENTS",
              "name": { "en": "Core Required Documents:\nA copy of the trademark.\nA copy of the trade license.", "ar": "الوثائق الأساسية:\nنسخة من العلامة" } } ] } ],
          "fees": { "groups": [ { "items": [
              { "label": { "en": "AED 750 (Regular Examination)", "ar": "750 درهم إماراتي (الفحص العادي)" }, "amount": 750 },
              { "label": { "en": "AED 2,250 (Expedited Examination within one business day)", "ar": "2250 درهم إماراتي (الفحص السريع)" }, "amount": 2250 },
              { "label": { "en": "Publication fee", "ar": "رسوم النشر" }, "amount": 500 } ] } ] }
        }
        """;

    [Fact]
    public void Migrated_prose_blocks_publishing()
    {
        var problems = ServiceContent.PublishProblems(Migrated);
        Assert.Contains("documentGroups/0/documents/0/name", problems.Fields);
        Assert.Contains("processingTime/value", problems.Fields);
        Assert.Contains("fees/groups/0/items/0/label", problems.Fields);
        Assert.Contains("fees/groups/0/items/1/label", problems.Fields);
        Assert.DoesNotContain("fees/groups/0/items/2/label", problems.Fields);
    }

    [Fact]
    public void Normalize_splits_names_extracts_durations_and_strips_repeated_amounts()
    {
        var root = JsonNode.Parse(Migrated)!.AsObject();
        Assert.True(ServiceContent.Normalize(root));

        var doc = root["documentGroups"]![0]!["documents"]![0]!;
        Assert.Equal("Core Required Documents", doc["name"]!["en"]!.GetValue<string>());
        Assert.Equal("A copy of the trademark.\nA copy of the trade license.", doc["description"]!["en"]!.GetValue<string>());
        Assert.Equal("الوثائق الأساسية", doc["name"]!["ar"]!.GetValue<string>());
        Assert.Equal("نسخة من العلامة", doc["description"]!["ar"]!.GetValue<string>());
        Assert.Equal((2, "months"), (root["processingTime"]!["value"]!.GetValue<int>(), root["processingTime"]!["unit"]!.GetValue<string>()));
        var items = root["fees"]!["groups"]![0]!["items"]!;
        Assert.Equal("Regular Examination", items[0]!["label"]!["en"]!.GetValue<string>());
        Assert.Equal("الفحص العادي", items[0]!["label"]!["ar"]!.GetValue<string>());
        Assert.Equal("Expedited Examination within one business day", items[1]!["label"]!["en"]!.GetValue<string>());
        Assert.Equal("Publication fee", items[2]!["label"]!["en"]!.GetValue<string>());

        Assert.False(ServiceContent.PublishProblems(root.ToJsonString()).Any);
        Assert.False(ServiceContent.Normalize(root)); // idempotent
    }

    [Fact]
    public void Details_are_complete_in_every_language_even_when_only_one_had_a_list()
    {
        var root = JsonNode.Parse("""{ "documentGroups": [ { "documents": [ { "name": { "en": "Documents:\nA\nB", "ar": "الوثائق" } } ] } ] }""")!.AsObject();
        Assert.True(ServiceContent.Normalize(root));
        var doc = root["documentGroups"]![0]!["documents"]![0]!;
        Assert.Equal(("Documents", "الوثائق"), (doc["name"]!["en"]!.GetValue<string>(), doc["name"]!["ar"]!.GetValue<string>()));
        Assert.Equal(("A\nB", "A\nB"), (doc["description"]!["en"]!.GetValue<string>(), doc["description"]!["ar"]!.GetValue<string>()));
    }

    [Fact]
    public void Synonyms_match_both_ways()
    {
        var synonyms = new[] { SearchSynonym.Create("Trademark", ["trade mark", "علامة تجارية"], "admin", DateTimeOffset.UtcNow).Value };
        Assert.Equal(["trade mark", "trademark", Dsp.Platform.Domain.Text.SearchNormalizer.Normalize("علامة تجارية")], SearchSynonym.Expand("trade mark", synonyms).Order(StringComparer.Ordinal));
        Assert.Equal(["patent"], SearchSynonym.Expand("patent", synonyms));
        Assert.True(SearchSynonym.Create("x", [], "admin", DateTimeOffset.UtcNow).IsFailure);
    }
}
