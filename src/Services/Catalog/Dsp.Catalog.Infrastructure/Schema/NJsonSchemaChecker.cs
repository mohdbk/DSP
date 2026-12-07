using Dsp.Catalog.Application.Abstractions;
using Dsp.Platform.Domain;
using NJsonSchema;

namespace Dsp.Catalog.Infrastructure.Schema;

/// <summary>Verifies that a form schema parses as JSON Schema (draft-07) and describes an object.</summary>
internal sealed class NJsonSchemaChecker : IJsonSchemaChecker
{
    public async Task<Result> CheckSchemaAsync(string schemaJson, CancellationToken cancellationToken)
    {
        try
        {
            var schema = await JsonSchema.FromJsonAsync(schemaJson, cancellationToken);
            if (schema.Type != JsonObjectType.Object && schema.Properties.Count == 0)
            {
                return Invalid("The form schema must describe an object (\"type\": \"object\").");
            }

            return Result.Success();
        }
        catch (Exception ex) when (ex is Newtonsoft.Json.JsonException or InvalidOperationException or NotSupportedException)
        {
            return Invalid($"The form schema is not a valid JSON Schema: {ex.Message}");
        }
    }

    private static Error Invalid(string message) => Error.Validation("Catalog.InvalidFormSchema", message,
        new Dictionary<string, string[]> { ["application/form/schema"] = [message] });
}
