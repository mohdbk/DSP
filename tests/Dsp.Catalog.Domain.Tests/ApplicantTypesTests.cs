using System.Text.Json.Nodes;
using Dsp.Catalog.Domain.Services;

namespace Dsp.Catalog.Domain.Tests;

public class ApplicantTypesTests
{
    private static JsonObject Doc(string en, string ar, params string[] channels) => new()
    {
        ["eligibleApplicants"] = new JsonObject { ["en"] = en, ["ar"] = ar },
        ["channels"] = new JsonArray([.. channels.Select(c => (JsonNode)JsonValue.Create(c)!)]),
    };

    private static string[] Codes(JsonObject doc) => [.. doc["applicantTypes"]!.AsArray().Select(n => n!.GetValue<string>())];

    [Fact]
    public void A_list_of_applicants_becomes_codes_and_the_text_goes()
    {
        var doc = Doc("Chartered Accountant / Accounting Firm / Accounting Firm Branch", "المحاسب القانوني / مكتب المحاسبة / فرع مكتب المحاسبة");

        Assert.True(ServiceContent.Normalize(doc));

        Assert.Equal(["chartered-accountants", "local-accounting-firms", "foreign-accounting-firm-branches"], Codes(doc));
        Assert.Null(doc["eligibleApplicants"]);
    }

    [Fact]
    public void Texts_with_conditions_keep_them_as_the_note()
    {
        var doc = Doc("Individuals and companies in UAE or from abroad", "الأفراد والشركات ( داخل وخارج الدولة)");

        Assert.True(ServiceContent.Normalize(doc));

        Assert.Equal(["individuals", "companies"], Codes(doc));
        Assert.NotNull(doc["eligibleApplicants"]);
    }

    [Fact]
    public void Punctuation_case_and_spacing_do_not_matter()
    {
        var doc = Doc("  Companies, establishments  and individuals. ", "");

        Assert.True(ServiceContent.Normalize(doc));

        Assert.Equal(["companies", "establishments", "individuals"], Codes(doc));
    }

    [Fact]
    public void Unknown_texts_and_documents_that_already_have_codes_are_left_alone()
    {
        var unknown = Doc("Holders of a fishing licence", "");
        Assert.False(ServiceContent.Normalize(unknown));
        Assert.Null(unknown["applicantTypes"]);

        var done = Doc("Companies", "");
        done["applicantTypes"] = new JsonArray("national-companies");
        Assert.False(ServiceContent.Normalize(done));
        Assert.Equal(["national-companies"], Codes(done));
    }

    [Fact]
    public void Channel_codes_follow_the_reference_list()
    {
        var doc = Doc("", "", "website", "smartApp", "serviceCentre");

        Assert.True(ServiceContent.Normalize(doc));

        Assert.Equal(["website", "smart-app", "service-centre"], doc["channels"]!.AsArray().Select(n => n!.GetValue<string>()));
    }
}
