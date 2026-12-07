using Dsp.Platform.Domain.Conditions;
using Dsp.Platform.Domain.Localization;
using Dsp.Workflow.Domain.Connectors;
using Dsp.Workflow.Domain.Processes;

namespace Dsp.Workflow.Domain.Tests;

public class RestStepTests
{
    private static LocalizedText L(string en) => LocalizedText.Of(("en", en), ("ar", en));

    private static ProcessValidationResult Validate(RestStep rest, ProcessCondition? condition = null) => ProcessValidator.Validate(new ProcessDefinition
    {
        Id = "rest",
        Name = L("Rest"),
        Start = rest.Id,
        Steps =
        [
            rest,
            new ConditionStep { Id = "check", Conditions = [condition ?? new ProcessCondition("stepResult", ConditionOperator.Equal, "200") { Step = "call", Field = "status" }], Then = "done", Else = "done" },
            new StatusStep { Id = "manual", Status = "UnderReview" },
            new StatusStep { Id = "done", Status = "Approved" },
        ],
    }, ["en", "ar"]);

    private static RestStep Call(string path = "/licences/{field:licence/number}") => new() { Id = "call", Connector = "licensing", Path = path, Next = "check", OnError = "manual" };

    private static void AssertError(ProcessValidationResult result, string code, string? field = null) =>
        Assert.Contains(result.Issues, i => i.Code == code && (field is null || i.Field == field));

    [Fact]
    public void A_valid_call_and_conditions_on_its_answer()
    {
        var result = Validate(Call());
        Assert.True(result.IsValid, string.Join("; ", result.Issues.Select(i => i.Code)));
    }

    [Fact]
    public void Calls_are_validated()
    {
        AssertError(Validate(Call() with { OnError = null }), "rest-onerror-missing", "onError");
        AssertError(Validate(Call("licences")), "rest-path-invalid", "path");
        AssertError(Validate(Call("/x?u=https://evil")), "rest-path-invalid", "path");
        AssertError(Validate(Call("/x/{field:a b}")), "rest-placeholder-invalid", "path");
        AssertError(Validate(Call("/x/{fact:nope}")), "rest-placeholder-invalid", "path");
        AssertError(Validate(Call() with { Body = new System.Text.Json.Nodes.JsonObject { ["a"] = 1 } }), "rest-body-invalid", "body");
        AssertError(Validate(Call() with { Connector = "Bad Code" }), "rest-connector-invalid");
        AssertError(Validate(Call() with { AcceptStatuses = [200] }), "rest-accept-invalid");
        AssertError(Validate(Call(), new ProcessCondition("stepResult", ConditionOperator.Equal, "x") { Step = "manual", Field = "status" }), "condition-step-invalid");
        AssertError(Validate(Call(), new ProcessCondition("stepResult", ConditionOperator.IsSet) { Step = "call" }), "condition-field-invalid");
    }

    [Fact]
    public void Placeholders_are_escaped_for_their_place()
    {
        string? Resolve(RestTemplate.Ref r) => r.Kind == "field" ? "A/B & \"C\"" : "DSP-1";
        Assert.Equal("/x/A%2FB%20%26%20%22C%22/DSP-1", RestTemplate.Fill("/x/{field:n}/{fact:referenceNumber}", Resolve, Uri.EscapeDataString));
        Assert.Equal("{\"n\":\"A/B & \\\"C\\\"\"}", RestTemplate.Fill("{\"n\":\"{field:n}\"}", Resolve, RestTemplate.JsonEscape));
    }

    [Fact]
    public void Connectors_need_an_address_without_a_query_and_a_sensible_timeout()
    {
        Assert.True(RestConnector.Create("licensing", L("Licensing"), "https://x.test/api/", null, 10, "a", DateTimeOffset.UtcNow).IsSuccess);
        Assert.Equal("https://x.test/api/licences/1", RestConnector.Create("licensing", L("L"), "https://x.test/api/", null, 10, "a", DateTimeOffset.UtcNow).Value.UrlFor("/licences/1"));
        Assert.True(RestConnector.Create("licensing", L("L"), "ftp://x.test", null, 10, "a", DateTimeOffset.UtcNow).IsFailure);
        Assert.True(RestConnector.Create("licensing", L("L"), "https://x.test/?k=1", null, 10, "a", DateTimeOffset.UtcNow).IsFailure);
        Assert.True(RestConnector.Create("licensing", L("L"), "https://x.test", null, 120, "a", DateTimeOffset.UtcNow).IsFailure);
        Assert.True(RestConnector.Create("Licensing!", L("L"), "https://x.test", null, 10, "a", DateTimeOffset.UtcNow).IsFailure);
    }

    [Fact]
    public void Certificate_steps_need_a_layout()
    {
        ProcessDefinition With(string template) => new()
        {
            Id = "cert", Name = L("Cert"), Start = "issue",
            Steps = [new CertificateStep { Id = "issue", Template = template, Next = "done" }, new StatusStep { Id = "done", Status = "Approved" }],
        };
        Assert.True(ProcessValidator.Validate(With("licence-certificate"), ["en", "ar"]).IsValid);
        AssertError(ProcessValidator.Validate(With(""), ["en", "ar"]), "certificate-template-invalid", "template");
        AssertError(ProcessValidator.Validate(With("Bad Code"), ["en", "ar"]), "certificate-template-invalid", "template");
    }
}
