using Dsp.Catalog.Application.Abstractions;
using Dsp.Platform.Domain;
using Dsp.Catalog.Domain.Services;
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
                return Invalid(ServiceMessages.FormObject);
            }

            return Result.Success();
        }
        catch (Exception ex) when (ex is Newtonsoft.Json.JsonException or InvalidOperationException or NotSupportedException)
        {
            return Invalid(ServiceMessages.BadSchema(ex.Message));
        }
    }

    private static Error Invalid(Message message) => Error.Invalid("Catalog.InvalidFormSchema", "application/form/schema", message);
}
