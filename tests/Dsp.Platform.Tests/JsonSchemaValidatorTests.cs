using Dsp.Platform.Infrastructure.Validation;

namespace Dsp.Platform.Tests;

public class JsonSchemaValidatorTests
{
    private const string Schema = """
        {
          "type": "object",
          "required": ["legalForm", "established"],
          "properties": {
            "legalForm": { "type": "string", "oneOf": [ { "const": "llc" }, { "const": "partnership" } ] },
            "established": { "type": "boolean" },
            "student": { "type": "object", "required": ["fullName"], "properties": { "fullName": { "type": "string", "minLength": 2 } } }
          },
          "if": { "properties": { "established": { "const": true } }, "required": ["established"] },
          "then": { "properties": { "licenceIssueDate": { "type": "string", "format": "date" } }, "required": ["licenceIssueDate"] },
          "else": { "properties": { "initialApprovalNumber": { "type": "string" } }, "required": ["initialApprovalNumber"] }
        }
        """;

    [Fact]
    public void Conditional_fields_are_enforced()
    {
        Assert.Contains("licenceIssueDate", JsonSchemaValidator.Validate(Schema, """{"legalForm":"llc","established":true}""").Keys);
        Assert.Contains("initialApprovalNumber", JsonSchemaValidator.Validate(Schema, """{"legalForm":"llc","established":false}""").Keys);
        Assert.Empty(JsonSchemaValidator.Validate(Schema, """{"legalForm":"llc","established":true,"licenceIssueDate":"2021-03-14"}"""));
        Assert.Empty(JsonSchemaValidator.Validate(Schema, """{"legalForm":"llc","established":false,"initialApprovalNumber":"IA-1"}"""));
    }

    [Fact]
    public void Errors_are_keyed_by_the_fields_path()
    {
        var errors = JsonSchemaValidator.Validate(Schema, """{"established":false,"initialApprovalNumber":"x","student":{}}""");
        Assert.Contains("legalForm", errors.Keys);        // missing at the root
        Assert.Contains("student/fullName", errors.Keys); // missing in a nested object
        Assert.Equal("This field is required.", errors["legalForm"][0]);
    }

    [Fact]
    public void Formats_and_allowed_values_are_checked()
    {
        Assert.Contains("licenceIssueDate", JsonSchemaValidator.Validate(Schema, """{"legalForm":"llc","established":true,"licenceIssueDate":"14/03/2021"}""").Keys);
        Assert.Contains("legalForm", JsonSchemaValidator.Validate(Schema, """{"legalForm":"Local Company","established":false,"initialApprovalNumber":"IA-1"}""").Keys);
    }
}

public class JsonSchemaListsTests
{
    private sealed class FakeLists : Dsp.Platform.Application.Abstractions.IReferenceLists
    {
        public Task<IReadOnlySet<string>?> ActiveCodesAsync(string listCode, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlySet<string>?>(listCode == "legal-forms" ? new HashSet<string> { "llc", "partnership" } : null);

        public Task<IReadOnlyList<Dsp.Platform.Application.Abstractions.ReferenceListItem>?> ActiveItemsAsync(string listCode, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<Dsp.Platform.Application.Abstractions.ReferenceListItem>?>(null);
    }

    private const string Schema = """
        { "type": "object", "properties": {
            "legalForm": { "type": "string", "x-dsp-list": "legal-forms" },
            "branches": { "type": "array", "items": { "type": "string", "x-dsp-list": "legal-forms" } },
            "other": { "type": "string", "x-dsp-list": "no-such-list" } } }
        """;

    [Fact]
    public async Task List_fields_accept_only_active_items_of_the_list()
    {
        var expanded = await JsonSchemaLists.ExpandAsync(Schema, new FakeLists(), CancellationToken.None);
        Assert.Empty(JsonSchemaValidator.Validate(expanded, """{"legalForm":"llc","branches":["partnership"]}"""));
        Assert.Contains("legalForm", JsonSchemaValidator.Validate(expanded, """{"legalForm":"Local Company"}""").Keys);
        Assert.Contains("branches/0", JsonSchemaValidator.Validate(expanded, """{"branches":["nope"]}""").Keys);
        Assert.Contains("other", JsonSchemaValidator.Validate(expanded, """{"other":"anything"}""").Keys); // unknown list allows nothing
    }

    [Fact]
    public async Task Schemas_without_lists_are_left_untouched()
    {
        const string plain = """{"type":"object"}""";
        Assert.Same(plain, await JsonSchemaLists.ExpandAsync(plain, new FakeLists(), CancellationToken.None));
    }
}
