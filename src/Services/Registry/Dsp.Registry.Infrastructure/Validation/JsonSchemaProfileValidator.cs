using System.Text.Json;
using Dsp.Platform.Domain;
using Dsp.Platform.Infrastructure.Validation;
using Dsp.Registry.Application.Abstractions;

namespace Dsp.Registry.Infrastructure.Validation;

/// <summary>Validates entity profiles against their type's JSON Schema (conditionals included). Error keys: "profile/&lt;path&gt;".</summary>
internal sealed class JsonSchemaProfileValidator(Dsp.Platform.Application.Abstractions.IReferenceLists lists) : IProfileValidator
{
    private const int MaxProfileBytes = 64 * 1024;

    public async Task<Result<string>> ValidateAsync(string schemaJson, JsonElement? profile, CancellationToken cancellationToken)
    {
        var json = profile is { ValueKind: JsonValueKind.Object } p ? p.GetRawText() : profile is null or { ValueKind: JsonValueKind.Null or JsonValueKind.Undefined } ? "{}" : null;
        if (json is null)
        {
            return Error.Invalid("Registry.InvalidProfile", "profile", SchemaMessages.NotObject);
        }

        if (json.Length > MaxProfileBytes)
        {
            return Error.Invalid("Registry.InvalidProfile", "profile", SchemaMessages.TooLarge);
        }

        var errors = JsonSchemaValidator.Check(await JsonSchemaLists.ExpandAsync(schemaJson, lists, cancellationToken), json, "profile");
        return errors.Any ? errors.ToError("Registry.InvalidProfile") : json;
    }
}
