using System.Text.Json.Nodes;
using Dsp.Catalog.Domain.Services;
using Dsp.Platform.Domain.Conditions;
using Dsp.Platform.Domain.Localization;

namespace Dsp.Catalog.Domain.Tests;

public class SubmissionRuleTests
{
    private static readonly ContentLanguages Languages = new(new HashSet<string>(["en", "ar"]), ["en", "ar"]);

    private const string Schema = """
        { "type": "object", "properties": {
            "renewal": { "type": "object", "properties": { "years": { "type": "integer" } } },
            "hasLicence": { "type": "boolean" } },
          "dependencies": { "hasLicence": { "properties": { "licenceNo": { "type": "string" } } } } }
        """;

    private static string Document(string rules) =>
        "{\"code\":\"SVC-1\",\"slug\":\"svc-one\",\"name\":{\"en\":\"S\",\"ar\":\"خ\"},\"summary\":{\"en\":\"S\",\"ar\":\"خ\"},\"topic\":\"general\"," +
        "\"application\":{\"mode\":\"internal\",\"form\":{\"schema\":" + Schema + "},\"rules\":" + rules + "}}";

    private const string Message = "\"message\":{\"en\":\"At least 1 year\",\"ar\":\"سنة على الأقل\"}";

    [Fact]
    public void Valid_rules_are_accepted_including_conditional_fields()
    {
        var result = ServiceDocument.Parse(Document(
            "[{\"conditions\":[{\"field\":\"renewal/years\",\"operator\":\"greaterThanOrEqual\",\"value\":\"1\"},{\"field\":\"licenceNo\",\"operator\":\"isSet\"}],\"match\":\"any\"," + Message + "}]"),
            Languages);

        Assert.True(result.IsSuccess, string.Join("; ", result.IsFailure ? result.Error.Details!.Select(d => d.Key + ": " + d.Value[0]) : []));
    }

    [Fact]
    public void Each_mistake_is_reported_at_its_place()
    {
        var result = ServiceDocument.Parse(Document(
            "[{\"conditions\":[{\"field\":\"nope\",\"operator\":\"equal\",\"value\":\"x\"},{\"field\":\"renewal/years\",\"operator\":\"bigger\"},{\"field\":\"renewal/years\",\"operator\":\"lessThan\"}]}," +
            "{\"conditions\":[]," + Message + "}]"),
            Languages);

        Assert.True(result.IsFailure);
        var errors = result.Error.Details!;
        Assert.Contains("application/rules/0/conditions/0/field", errors.Keys);
        Assert.Contains("application/rules/0/conditions/1/operator", errors.Keys);
        Assert.Contains("application/rules/0/conditions/2/value", errors.Keys);
        Assert.Contains("application/rules/0/message", errors.Keys);
        Assert.Contains("application/rules/1/conditions", errors.Keys);
    }

    [Fact]
    public void Messages_need_every_required_language()
    {
        var result = ServiceDocument.Parse(Document(
            "[{\"conditions\":[{\"field\":\"hasLicence\",\"operator\":\"equal\",\"value\":\"true\"}],\"message\":{\"en\":\"Licence holders only\"}}]"),
            Languages);

        Assert.True(result.IsFailure);
        Assert.Contains("application/rules/0/message/ar", result.Error.Details!.Keys);
    }

    [Fact]
    public void Rules_are_evaluated_against_application_data()
    {
        var rules = FieldRules.Parse(
            "[{\"conditions\":[{\"field\":\"renewal/years\",\"operator\":\"greaterThanOrEqual\",\"value\":\"1\"}]," + Message + "}," +
            "{\"conditions\":[{\"field\":\"hasLicence\",\"operator\":\"equal\",\"value\":\"true\"},{\"field\":\"licenceNo\",\"operator\":\"isSet\"}],\"match\":\"all\"," + Message + "}]");

        Assert.Equal(ConditionMatch.All, rules[0].Match); // default
        Assert.Equal("سنة على الأقل", rules[0].Message.Get("ar"));
        Assert.Empty(FieldRules.Failed(rules, JsonNode.Parse("""{ "renewal": { "years": 2 }, "hasLicence": true, "licenceNo": "L-1" }""")));
        Assert.Equal([0, 1], FieldRules.Failed(rules, JsonNode.Parse("""{ "renewal": { "years": 0 }, "hasLicence": true }""")));
        Assert.Equal([0, 1], FieldRules.Failed(rules, JsonNode.Parse("{}"))); // a missing value never meets a comparison
    }

    [Fact]
    public void Stored_documents_load_without_checking_rules()
    {
        var document = ServiceDocument.Load(Document("[{\"conditions\":[]}]"));
        Assert.Equal("SVC-1", document.Header.Code);
    }
}
