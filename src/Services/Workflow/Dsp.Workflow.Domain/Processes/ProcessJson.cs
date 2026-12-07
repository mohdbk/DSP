using System.Text.Json;
using System.Text.Json.Serialization;

namespace Dsp.Workflow.Domain.Processes;

/// <summary>The one JSON shape of a process (camelCase, "type" discriminator in any position, nulls omitted).</summary>
public static class ProcessJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        AllowOutOfOrderMetadataProperties = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        RespectRequiredConstructorParameters = true,
    };

    public static string Serialize(ProcessDefinition process) => JsonSerializer.Serialize(process, Options);

    /// <exception cref="JsonException">Malformed JSON, unknown step type or missing required property.</exception>
    public static ProcessDefinition Deserialize(string json) =>
        JsonSerializer.Deserialize<ProcessDefinition>(json, Options) ?? throw new JsonException("The process is empty.");
}
