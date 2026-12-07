using Dsp.Applications.Domain.Applications;
using Dsp.Platform.Domain.Localization;

namespace Dsp.Applications.Domain.Tests;

public sealed class SearchIndexTests
{
    private const string Schema = """
        { "type": "object", "properties": {
            "student": { "type": "object", "properties": { "fullName": { "type": "string" }, "dateOfBirth": { "type": "string" } } },
            "siblings": { "type": "array", "items": { "type": "object", "properties": { "name": { "type": "string" }, "secret": { "type": "string", "x-dsp-searchable": false } } } },
            "notes": { "type": "string", "x-dsp-searchable": false } } }
        """;

    private static IReadOnlyList<SearchEntry> Index(string data)
    {
        var service = new ServiceSnapshot(Guid.NewGuid(), 1, "C", LocalizedText.Of(("en", "S"), ("ar", "س")), 0, "AED", true, null, Schema, "{}", "[]");
        var applicant = new Applicant("u1", LocalizedText.Of(("en", "Ahmed"), ("ar", "أحمد"), ("ur", "احمد")), "784-1990-1234567-1", null);
        return ServiceApplication.Submit("DSP-2026-000042", service, applicant, data, DateTimeOffset.UtcNow).Value.SearchEntries;
    }

    [Fact]
    public void Every_leaf_is_indexed_with_slash_paths_including_array_items()
    {
        var entries = Index("""{"student":{"fullName":"Sara","dateOfBirth":"2010-05-01"},"siblings":[{"name":"Omar"}]}""");

        Assert.Contains(entries, e => e.Path == "student/fullName" && e.Value == "sara");
        Assert.Contains(entries, e => e.Path == "siblings/0/name" && e.Value == "omar");
        Assert.Contains(entries, e => e.Path == "student/dateOfBirth" && e.Date == new DateOnly(2010, 5, 1));
    }

    [Fact]
    public void Properties_marked_not_searchable_are_excluded_including_inside_arrays()
    {
        var entries = Index("""{"notes":"medical","siblings":[{"name":"Omar","secret":"x1"},{"name":"Laila","secret":"x2"}]}""");

        Assert.DoesNotContain(entries, e => e.Path == "notes");
        Assert.DoesNotContain(entries, e => e.Path.EndsWith("/secret", StringComparison.Ordinal));
        Assert.Contains(entries, e => e.Path == "siblings/1/name");
    }

    [Fact]
    public void Reference_applicant_name_and_emirates_id_are_indexed_normalised()
    {
        var entries = Index("{}");

        Assert.Contains(entries, e => e.Path == SearchIndex.ReferencePath && e.Value == "dsp-2026-000042");
        Assert.Contains(entries, e => e.Path == SearchIndex.ApplicantNamePath && e.Value == "احمد"); // hamza folded
        Assert.Contains(entries, e => e.Path == SearchIndex.EmiratesIdPath && e.Value == "784199012345671");
    }
}
