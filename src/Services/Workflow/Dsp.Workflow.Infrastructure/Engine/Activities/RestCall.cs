using System.Text.Json;
using System.Text.Json.Nodes;
using Dsp.Platform.Application.Abstractions;
using Dsp.Workflow.Application.Abstractions;
using Dsp.Workflow.Domain.Processes;
using Elsa.Workflows;
using Elsa.Workflows.Activities.Flowchart.Attributes;
using Elsa.Workflows.Attributes;
using Elsa.Workflows.Models;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Dsp.Workflow.Infrastructure.Engine.Activities;

/// <summary>
/// Calls an external system through a connector (compiled from a DSP process "rest" step), saves the answer
/// <c>{ status, ok, body, error }</c> for later conditions and leaves through Done, or Failed when the call failed
/// (unreachable, timed out, an error status that is not accepted, or the connector is missing or inactive).
/// </summary>
[Activity("Dsp", "DSP", "Calls an external system and saves its answer for later conditions.", DisplayName = "External call")]
[FlowNode(StepPorts.Done, StepPorts.Failed)]
public class RestCall : Activity
{
    [Input(Description = "Connector code (managed in the back office).")]
    public Input<string> Connector { get; set; } = default!;

    [Input(Description = "get, post or put.")]
    public Input<string> Method { get; set; } = new("get");

    [Input(Description = "Path with {field:…}/{fact:…} placeholders.")]
    public Input<string> Path { get; set; } = new("/");

    [Input(Description = "JSON body with placeholders in string values (post/put).")]
    public Input<string?> Body { get; set; } = default!;

    [Input(Description = "Error statuses that still count as an answer, e.g. [404].")]
    public Input<ICollection<int>?> AcceptStatuses { get; set; } = default!;

    [Input(Description = "Extra attempts after a transient failure (no answer, 408, 429, 502, 503, 504).")]
    public Input<int> Retries { get; set; } = new(0);

    [Input(Description = "Set by the process compiler: enclosing parallel branches, outermost first. Skipped when one was abandoned.")]
    public Input<ICollection<string>?> BranchPath { get; set; } = default!;

    protected override async ValueTask ExecuteAsync(ActivityExecutionContext context)
    {
        if (BranchDecisions.IsAbandoned(context.WorkflowExecutionContext, context.Get(BranchPath)))
        {
            await context.CompleteActivityWithOutcomesAsync(StepPorts.Done);
            return;
        }

        var applicationId = WorkflowInputs.ApplicationId(context);
        var method = Enum.TryParse<RestMethod>(context.Get(Method), ignoreCase: true, out var m) ? m : RestMethod.Get;
        var accepted = context.Get(AcceptStatuses) ?? [];

        await using var scope = context.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();
        var services = scope.ServiceProvider;
        var data = await services.GetRequiredService<IApplicationDataStore>().GetAsync(applicationId, context.CancellationToken);
        var dataNode = string.IsNullOrWhiteSpace(data) ? null : JsonNode.Parse(data);
        string? Resolve(RestTemplate.Ref r) => r.Kind == "field" ? Text(Read(dataNode, r.Name)) : Fact(context, r.Name);

        var path = RestTemplate.Fill(context.Get(Path) ?? "/", Resolve, Uri.EscapeDataString);
        var body = context.Get(Body) is { Length: > 0 } template
            ? RestTemplate.Fill(template, Resolve, RestTemplate.JsonEscape)
            : null;

        RestCallResult result;
        var attempts = 0;
        var connector = await services.GetRequiredService<IRestConnectorRepository>().GetAsync(context.Get(Connector) ?? string.Empty, context.CancellationToken);
        if (connector is not { IsActive: true })
        {
            result = new RestCallResult(0, null, $"Connector '{context.Get(Connector)}' does not exist or is inactive.");
        }
        else
        {
            var caller = services.GetRequiredService<IRestCaller>();
            var retries = Math.Clamp(context.Get(Retries), 0, RestStep.MaxRetries);
            while (true)
            {
                attempts++;
                result = await caller.CallAsync(connector, method, path, body, context.CancellationToken);
                if (result.IsSuccess || accepted.Contains(result.Status) || !RestRetry.IsTransient(result) || attempts > retries)
                {
                    break;
                }

                var wait = RestRetry.Delay(attempts, result.RetryAfter);
                services.GetRequiredService<ILogger<RestCall>>().LogInformation(
                    "External call {Step} of application {ApplicationId} failed ({Error}); attempt {Attempt} of {Attempts} in {Seconds} s",
                    context.Activity.Id, applicationId, result.Error, attempts + 1, retries + 1, (int)wait.TotalSeconds);
                await Task.Delay(wait, context.CancellationToken);
            }
        }

        var ok = result.IsSuccess || accepted.Contains(result.Status);
        var answer = new JsonObject
        {
            ["status"] = result.Status,
            ["ok"] = ok,
            ["body"] = result.Body is null ? null : JsonNode.Parse(result.Body),
            ["error"] = ok ? null : result.Error,
            ["attempts"] = attempts,
        };
        await services.GetRequiredService<IStepResultStore>().SetAsync(applicationId, context.Activity.Id, answer.ToJsonString(), DateTimeOffset.UtcNow, context.CancellationToken);
        await services.GetRequiredService<IUnitOfWork>().SaveChangesAsync(context.CancellationToken);

        if (!ok)
        {
            services.GetRequiredService<ILogger<RestCall>>().LogWarning("External call {Step} of application {ApplicationId} failed: {Error}", context.Activity.Id, applicationId, result.Error);
        }

        await context.CompleteActivityWithOutcomesAsync(ok ? StepPorts.Done : StepPorts.Failed);
    }

    private static string? Fact(ActivityExecutionContext context, string name) => name switch
    {
        "applicationId" => WorkflowInputs.ApplicationId(context).ToString(),
        "referenceNumber" => WorkflowInputs.Get(context, WorkflowInputKeys.ReferenceNumber),
        _ => ProcessFacts.Find(name) is { InputKey.Length: > 0 } fact ? WorkflowInputs.Get(context, fact.InputKey) : null,
    };

    private static JsonNode? Read(JsonNode? root, string path)
    {
        var node = root;
        foreach (var segment in path.Split('/'))
        {
            node = node is JsonObject obj && obj.TryGetPropertyValue(segment, out var next) ? next : null;
        }

        return node;
    }

    private static string? Text(JsonNode? node) => node switch
    {
        null => null,
        JsonValue v when v.GetValueKind() == JsonValueKind.String => v.GetValue<string>(),
        _ => node.ToJsonString(),
    };
}
