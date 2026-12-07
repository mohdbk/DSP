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
            return Error.Invalid("Applications.InvalidData", "", SchemaMessages.NotObject);
        }

        var json = data.GetRawText();
        if (json.Length > MaxDataBytes)
        {
            return Error.Invalid("Applications.InvalidData", "", SchemaMessages.TooLarge);
        }

        var errors = JsonSchemaValidator.Check(await JsonSchemaLists.ExpandAsync(schemaJson, lists, cancellationToken), json);
        return errors.Any ? errors.ToError("Applications.InvalidData") : json;
    }
}
