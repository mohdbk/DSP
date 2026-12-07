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
            return Invalid(new() { ["profile"] = ["The profile must be a JSON object."] });
        }

        if (json.Length > MaxProfileBytes)
        {
            return Invalid(new() { ["profile"] = ["The profile is too large."] });
        }

        var errors = JsonSchemaValidator.Validate(await JsonSchemaLists.ExpandAsync(schemaJson, lists, cancellationToken), json);
        return errors.Count == 0
            ? json
            : Invalid(errors.ToDictionary(e => string.IsNullOrEmpty(e.Key) ? "profile" : $"profile/{e.Key}", e => e.Value));
    }

    private static Error Invalid(Dictionary<string, string[]> details) =>
        Error.Validation("Registry.InvalidProfile", "Some profile fields are missing or invalid.", details);
}
