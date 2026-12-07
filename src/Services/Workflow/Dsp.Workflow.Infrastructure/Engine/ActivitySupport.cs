using Dsp.Workflow.Domain.Processes;
using System.Globalization;
using System.Text.Json;
using Dsp.Platform.Application.Abstractions;
using Dsp.Workflow.Application.Abstractions;
using Elsa.Expressions.Models;
using Elsa.Extensions;
using Elsa.Workflows;
using Microsoft.Extensions.DependencyInjection;

namespace Dsp.Workflow.Infrastructure.Engine;

/// <summary>Reads the standard DSP workflow inputs (see <see cref="WorkflowInputKeys"/>).</summary>
public static class WorkflowInputs
{
    private const string PropertyPrefix = "dsp:input:";

    /// <summary>
    /// Reads a start input of the workflow. Elsa replaces <c>WorkflowInput</c> with the resume payload when a bookmark
    /// resumes, so the original inputs are snapshotted into the (persisted) workflow properties on first access and
    /// read from there afterwards.
    /// </summary>
    public static string? Get(ActivityExecutionContext context, string key)
    {
        var properties = context.WorkflowExecutionContext.Properties;
        var input = context.WorkflowInput;

        if (input.ContainsKey(WorkflowInputKeys.ApplicationId) && !properties.ContainsKey(PropertyPrefix + WorkflowInputKeys.ApplicationId))
        {
            foreach (var (name, value) in input)
            {
                if (AsString(value) is { } text)
                {
                    properties[PropertyPrefix + name] = text;
                }
            }
        }

        if (input.TryGetValue(key, out var direct) && AsString(direct) is { } fromInput)
        {
            return fromInput;
        }

        return properties.TryGetValue(PropertyPrefix + key, out var stored) ? AsString(stored) : null;
    }

    public static string? Get(ExpressionExecutionContext context, string key) => AsString(context.GetInput(key));

    public static string Required(ActivityExecutionContext context, string key) =>
        Get(context, key) is { Length: > 0 } value
            ? value
            : throw new InvalidOperationException($"Workflow input '{key}' is missing. Was the workflow started by an application submission?");

    public static Guid ApplicationId(ActivityExecutionContext context) =>
        Guid.TryParse(Get(context, WorkflowInputKeys.ApplicationId) ?? context.WorkflowExecutionContext.CorrelationId, out var id)
            ? id
            : throw new InvalidOperationException("The workflow has no application id (input or correlation id).");

    public static decimal Fee(ExpressionExecutionContext context) =>
        decimal.TryParse(Get(context, WorkflowInputKeys.Fee), NumberStyles.Number, CultureInfo.InvariantCulture, out var fee) ? fee : 0m;

    private static string? AsString(object? value) => value switch
    {
        null => null,
        string s => s,
        JsonElement { ValueKind: JsonValueKind.String } e => e.GetString(),
        JsonElement { ValueKind: JsonValueKind.Null or JsonValueKind.Undefined } => null,
        JsonElement e => e.GetRawText(),
        IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString(),
    };
}

/// <summary>Workflow-instance properties DSP activities share (persisted with the instance).</summary>
internal static class WorkflowProperties
{
    /// <summary>Note of the most recently completed human task; a status step can copy it into the history.</summary>
    public const string LastTaskNote = "dsp:lastTaskNote";

    /// <summary>The reasons (JSON array of { code, label }) of the most recently completed human task.</summary>
    public const string LastTaskReasons = "dsp:lastTaskReasons";

    /// <summary>The fields to correct (JSON array of property names) chosen with the most recently completed human task.</summary>
    public const string LastTaskCorrectionFields = "dsp:lastTaskCorrectionFields";
}

internal static class ActivityMessaging
{
    /// <summary>
    /// Publishes through the transactional outbox in a dedicated scope: the message is committed to the
    /// workflow database and delivered to RabbitMQ by the outbox delivery service (at-least-once).
    /// </summary>
    public static async Task PublishAsync<T>(ActivityExecutionContext context, T message)
        where T : class
    {
        await using var scope = context.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IEventBus>().PublishAsync(message, context.CancellationToken);
        await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(context.CancellationToken);
    }
}

/// <summary>Bookmark stimuli. Their JSON is hashed by Elsa, so the sender must build an identical value to resume.</summary>
public sealed record HumanTaskStimulus(string TaskId);

public sealed record PaymentCompletedStimulus(string ApplicationId);

public sealed record ResubmissionStimulus(string ApplicationId);

/// <summary>Reads values from the application's current data (kept by <see cref="IApplicationDataStore"/>).</summary>
internal static class ApplicationData
{
    /// <summary>The value at a slash-separated path, for conditions: a list (array), a single value as text, or missing.</summary>
    public static async Task<ConditionValue> ValueAsync(ActivityExecutionContext context, string path)
    {
        await using var scope = context.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();
        var json = await scope.ServiceProvider.GetRequiredService<IApplicationDataStore>().GetAsync(WorkflowInputs.ApplicationId(context), context.CancellationToken);
        return ValueAt(json, path);
    }

    /// <summary>The value at a slash-separated path of a JSON document, for conditions.</summary>
    public static ConditionValue ValueAt(string? json, string path)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return ConditionValue.Missing;
        }

        var node = System.Text.Json.Nodes.JsonNode.Parse(json);
        foreach (var segment in path.Split('/'))
        {
            node = node is System.Text.Json.Nodes.JsonObject obj && obj.TryGetPropertyValue(segment, out var next) ? next : null;
        }

        return node switch
        {
            null => ConditionValue.Missing,
            System.Text.Json.Nodes.JsonArray array => new ConditionValue(null, [.. array.Where(i => i is not null).Select(i => i is System.Text.Json.Nodes.JsonValue v ? Text(v) : i!.ToJsonString())]),
            System.Text.Json.Nodes.JsonValue value => new ConditionValue(Text(value)),
            _ => new ConditionValue(node.ToJsonString()),
        };

        static string Text(System.Text.Json.Nodes.JsonValue v) => v.GetValueKind() switch
        {
            System.Text.Json.JsonValueKind.String => v.GetValue<string>(),
            System.Text.Json.JsonValueKind.True => "true",
            System.Text.Json.JsonValueKind.False => "false",
            _ => v.ToJsonString(),
        };
    }

    /// <summary>
    /// The number at a slash-separated path (e.g. "renewal/years"); null when the path is missing or empty. A value that
    /// is present but not a number fails the step, so a wrong form never silently changes a term or a fee.
    /// </summary>
    public static async Task<decimal?> NumberAsync(ActivityExecutionContext context, string path)
    {
        await using var scope = context.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();
        var json = await scope.ServiceProvider.GetRequiredService<IApplicationDataStore>().GetAsync(WorkflowInputs.ApplicationId(context), context.CancellationToken);
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        using var document = System.Text.Json.JsonDocument.Parse(json);
        var node = document.RootElement;
        foreach (var segment in path.Split('/'))
        {
            if (node.ValueKind != System.Text.Json.JsonValueKind.Object || !node.TryGetProperty(segment, out node))
            {
                return null;
            }
        }

        return node.ValueKind switch
        {
            System.Text.Json.JsonValueKind.Number => node.GetDecimal(),
            System.Text.Json.JsonValueKind.String when string.IsNullOrWhiteSpace(node.GetString()) => null,
            System.Text.Json.JsonValueKind.String when decimal.TryParse(node.GetString(), System.Globalization.NumberStyles.Number,
                System.Globalization.CultureInfo.InvariantCulture, out var parsed) => parsed,
            System.Text.Json.JsonValueKind.Null => null,
            _ => throw new InvalidOperationException($"The application field '{path}' is not a number."),
        };
    }
}
