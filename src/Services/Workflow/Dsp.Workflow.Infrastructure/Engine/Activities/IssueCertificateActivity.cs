using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using Dsp.Contracts.Documents;
using Dsp.Platform.Domain.Localization;
using Dsp.Workflow.Application.Abstractions;
using Elsa.Workflows;
using Elsa.Workflows.Attributes;
using Elsa.Workflows.Models;
using Microsoft.Extensions.DependencyInjection;

namespace Dsp.Workflow.Infrastructure.Engine.Activities;

/// <summary>
/// Asks the Documents module to issue a certificate (compiled from a DSP process "certificate" step) with a snapshot of
/// the application, through the outbox, and continues. A missing layout parks the request in the error queue.
/// </summary>
[Activity("Dsp", "DSP", "Issues a certificate (PDF with a verification QR code) from a layout.", DisplayName = "Certificate")]
public class IssueCertificateActivity : CodeActivity
{
    [Input(Description = "Certificate layout code.")]
    public Input<string> Template { get; set; } = default!;

    [Input(Description = "Set by the process compiler: enclosing parallel branches, outermost first. Skipped when one was abandoned.")]
    public Input<ICollection<string>?> BranchPath { get; set; } = default!;

    protected override async ValueTask ExecuteAsync(ActivityExecutionContext context)
    {
        if (BranchDecisions.IsAbandoned(context.WorkflowExecutionContext, context.Get(BranchPath)))
        {
            return;
        }

        var applicationId = WorkflowInputs.ApplicationId(context);
        string? data;
        await using (var scope = context.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope())
        {
            data = await scope.ServiceProvider.GetRequiredService<IApplicationDataStore>().GetAsync(applicationId, context.CancellationToken);
        }

        var organization = Guid.TryParse(WorkflowInputs.Get(context, WorkflowInputKeys.OrganizationId), out var org) ? org : (Guid?)null;
        var applicantName = Localized(WorkflowInputs.Get(context, WorkflowInputKeys.ApplicantName));
        var organizationName = Localized(WorkflowInputs.Get(context, WorkflowInputKeys.OrganizationName));
        var snapshot = new JsonObject
        {
            ["application"] = new JsonObject
            {
                ["referenceNumber"] = WorkflowInputs.Get(context, WorkflowInputKeys.ReferenceNumber),
                ["serviceCode"] = WorkflowInputs.Get(context, WorkflowInputKeys.ServiceCode),
                ["serviceName"] = JsonNode.Parse(Localized(WorkflowInputs.Get(context, WorkflowInputKeys.ServiceName)).ToJson()),
                ["applicantName"] = JsonNode.Parse(applicantName.ToJson()),
                ["organizationName"] = organization is null ? null : JsonNode.Parse(organizationName.ToJson()),
                ["submittedFor"] = organization is null ? "person" : "organization",
            },
            ["data"] = string.IsNullOrWhiteSpace(data) ? new JsonObject() : JsonNode.Parse(data),
        };

        // Deterministic per step execution: a replayed activity does not issue a second certificate.
        var commandId = new Guid(MD5.HashData(Encoding.UTF8.GetBytes($"{context.WorkflowExecutionContext.Id}:{context.Id}")));
        var holder = organization is null ? applicantName : organizationName;
        await ActivityMessaging.PublishAsync(context, new IssueCertificate(commandId, context.Get(Template)!, applicationId, null,
            organization is null ? WorkflowInputs.Get(context, WorkflowInputKeys.ApplicantUserId) : null, organization,
            holder.Values.ToDictionary(kv => kv.Key, kv => kv.Value), snapshot.ToJsonString(), null, DateTimeOffset.UtcNow));
    }

    private static LocalizedText Localized(string? json)
    {
        try
        {
            return string.IsNullOrWhiteSpace(json) ? LocalizedText.Empty : LocalizedText.FromJson(json);
        }
        catch (System.Text.Json.JsonException)
        {
            return LocalizedText.Of(("en", json!));
        }
    }
}
