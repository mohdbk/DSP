using System.Text.Json;
using Dsp.Applications.Application.Abstractions;
using Dsp.Platform.Domain;
using Dsp.Platform.Infrastructure.Validation;

namespace Dsp.Applications.Infrastructure.Validation;

/// <summary>JSON Schema validation (draft-07+, conditionals included; JsonSchema.Net, MIT). Error keys are slash paths, e.g. "student/fullName".</summary>
internal sealed class JsonSchemaFormDataValidator(Dsp.Platform.Application.Abstractions.IReferenceLists lists) : IFormDataValidator
{
    private const int MaxDataBytes = 256 * 1024;

    public async Task<Result<string>> ValidateAsync(string schemaJson, JsonElement data, CancellationToken cancellationToken)
    {
        if (data.ValueKind != JsonValueKind.Object)
        {
            return Invalid(new() { [""] = ["Application data must be a JSON object."] });
        }

        var json = data.GetRawText();
        if (json.Length > MaxDataBytes)
        {
            return Invalid(new() { [""] = ["Application data is too large."] });
        }

        var errors = JsonSchemaValidator.Validate(await JsonSchemaLists.ExpandAsync(schemaJson, lists, cancellationToken), json);
        return errors.Count == 0 ? json : Invalid(errors);
    }

    private static Error Invalid(Dictionary<string, string[]> details) =>
        Error.Validation("Applications.InvalidData", "Some fields are missing or invalid.", details);
}
