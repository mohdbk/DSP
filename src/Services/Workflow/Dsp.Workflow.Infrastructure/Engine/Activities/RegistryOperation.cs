using Dsp.Contracts.Registry;
using Dsp.Platform.Domain.Localization;
using Dsp.Workflow.Application.Abstractions;
using Elsa.Workflows;
using Elsa.Workflows.Attributes;
using Elsa.Workflows.Models;
using Microsoft.Extensions.DependencyInjection;

namespace Dsp.Workflow.Infrastructure.Engine.Activities;

/// <summary>
/// Issues, renews, amends or changes the status of a registry item (compiled from a DSP process "registry" step). Sends the
/// command to the Registry module through the outbox and continues; the Registry applies it idempotently and parks
/// failures in its error queue (so a licence that should have been issued is never silently lost).
/// </summary>
[Activity("Dsp", "DSP", "Issues, renews, amends, suspends, resumes, revokes or cancels a registry item (licence, branch, certificate…).", DisplayName = "Registry")]
public class RegistryOperation : CodeActivity
{
    [Input(Description = "issue, renew, amend, suspend, resume, revoke, cancel, registerEntity, addRepresentative, removeRepresentative or transferOwnership.")]
    public Input<string> Action { get; set; } = new("issue");

    [Input(Description = "Item type code to issue, e.g. trade-licence.")]
    public Input<string?> ItemType { get; set; } = default!;

    [Input(Description = "Issue under the item the application is about (e.g. a branch under its licence).")]
    public Input<bool> UnderSubjectItem { get; set; } = new(false);

    [Input(Description = "Issue / renew: term in months (empty = the type's validity).")]
    public Input<int?> Months { get; set; } = default!;

    [Input(Description = "Issue / renew: path of a number in the application data giving the term chosen by the applicant.")]
    public Input<string?> TermField { get; set; } = default!;

    [Input(Description = "years or months: the unit of the term field.")]
    public Input<string> TermUnit { get; set; } = new("years");

    [Input(Description = "Status changes: reason for the item history (empty = the last task note).")]
    public Input<string?> Note { get; set; } = default!;

    [Input(Description = "Transfer ownership: the role the previous owner keeps (empty = they leave the entity).")]
    public Input<string?> PreviousOwnerRole { get; set; } = default!;

    [Input(Description = "Set by the process compiler: enclosing parallel branches, outermost first. Skipped when one was abandoned.")]
    public Input<ICollection<string>?> BranchPath { get; set; } = default!;

    protected override async ValueTask ExecuteAsync(ActivityExecutionContext context)
    {
        if (BranchDecisions.IsAbandoned(context.WorkflowExecutionContext, context.Get(BranchPath)))
        {
            return;
        }

        var applicationId = WorkflowInputs.ApplicationId(context);
        var action = (context.Get(Action) ?? "issue").Trim().ToLowerInvariant();
        var now = DateTimeOffset.UtcNow;
        var subject = Guid.TryParse(WorkflowInputs.Get(context, WorkflowInputKeys.RegistryItemId), out var id) ? id : (Guid?)null;

        object command = action switch
        {
            "issue" => await IssueAsync(context, applicationId, subject, now),
            "renew" => new RenewRegistryItem(Guid.NewGuid(), RequireSubject(subject, action), await TermAsync(context), applicationId, now),
            "amend" => new AmendRegistryItem(Guid.NewGuid(), RequireSubject(subject, action), await DataAsync(context, applicationId), applicationId, now),
            "suspend" => Status("Suspended"),
            "resume" => Status("Active"),
            "revoke" => Status("Revoked"),
            "cancel" => Status("Cancelled"),
            "registerentity" => new RegisterEntityFromApplication(
                Guid.NewGuid(),
                applicationId,
                WorkflowInputs.Required(context, WorkflowInputKeys.ReferenceNumber),
                WorkflowInputs.Required(context, WorkflowInputKeys.ApplicantUserId),
                LocalizedText.FromJson(WorkflowInputs.Get(context, WorkflowInputKeys.ApplicantName) is { Length: > 0 } n ? n : "{}").Values,
                await DataAsync(context, applicationId),
                now)
            {
                ApplicantEmiratesId = WorkflowInputs.Get(context, WorkflowInputKeys.ApplicantEmiratesId) is { Length: > 0 } eid ? eid : null,
            },
            "addrepresentative" => await RepresentativesAsync("add"),
            "removerepresentative" => await RepresentativesAsync("remove"),
            "transferownership" => await RepresentativesAsync("transferOwnership"),
            _ => throw new InvalidOperationException($"Unknown registry action '{action}'."),
        };

        await ActivityMessaging.PublishAsync(context, command);

        async Task<ChangeEntityRepresentatives> RepresentativesAsync(string change) => new(
            Guid.NewGuid(),
            Guid.TryParse(WorkflowInputs.Get(context, WorkflowInputKeys.OrganizationId), out var entityId)
                ? entityId
                : throw new InvalidOperationException($"Cannot {change} a representative: the application is not made for an entity."),
            change,
            await DataAsync(context, applicationId),
            change == "transferOwnership" && context.Get(PreviousOwnerRole) is { Length: > 0 } keep ? keep : null,
            applicationId,
            WorkflowInputs.Required(context, WorkflowInputKeys.ReferenceNumber),
            now);

        ChangeRegistryItemStatus Status(string status) =>
            new(Guid.NewGuid(), RequireSubject(subject, action), status, NoteFor(context), applicationId, now);
    }

    private async Task<IssueRegistryItem> IssueAsync(ActivityExecutionContext context, Guid applicationId, Guid? subject, DateTimeOffset now)
    {
        var type = context.Get(ItemType);
        if (string.IsNullOrWhiteSpace(type))
        {
            throw new InvalidOperationException("The registry step has no item type to issue.");
        }

        var organizationId = WorkflowInputs.Get(context, WorkflowInputKeys.OrganizationId);
        var forOrganization = Guid.TryParse(organizationId, out _);
        var holderName = forOrganization
            ? LocalizedText.FromJson(WorkflowInputs.Get(context, WorkflowInputKeys.OrganizationName) is { Length: > 0 } o ? o : "{}")
            : LocalizedText.FromJson(WorkflowInputs.Get(context, WorkflowInputKeys.ApplicantName) is { Length: > 0 } a ? a : "{}");

        return new IssueRegistryItem(
            Guid.NewGuid(),
            type.Trim(),
            forOrganization ? "Entity" : "Person",
            forOrganization ? organizationId! : WorkflowInputs.Required(context, WorkflowInputKeys.ApplicantUserId),
            holderName.Values,
            await DataAsync(context, applicationId),
            applicationId,
            now)
        {
            ParentItemId = context.Get(UnderSubjectItem) ? RequireSubject(subject, "issue under the subject item") : null,
            Months = await TermAsync(context),
        };
    }

    /// <summary>The term in months: the applicant's choice (term field) when given, else the step's months, else the type default (null).</summary>
    private async Task<int?> TermAsync(ActivityExecutionContext context)
    {
        if (context.Get(TermField) is { Length: > 0 } field && await ApplicationData.NumberAsync(context, field) is { } value)
        {
            var months = string.Equals(context.Get(TermUnit), "months", StringComparison.OrdinalIgnoreCase) ? value : value * 12;
            if (months != decimal.Truncate(months) || months < 1)
            {
                throw new InvalidOperationException($"The term in '{field}' must be a whole, positive number.");
            }

            return (int)months;
        }

        return context.Get(Months);
    }

    private static async Task<string> DataAsync(ActivityExecutionContext context, Guid applicationId)
    {
        await using var scope = context.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IApplicationDataStore>().GetAsync(applicationId, context.CancellationToken) ?? "{}";
    }

    private string? NoteFor(ActivityExecutionContext context) =>
        context.Get(Note) is { Length: > 0 } note ? note
        : context.WorkflowExecutionContext.Properties.TryGetValue(WorkflowProperties.LastTaskNote, out var last) ? last?.ToString()
        : null;

    private static Guid RequireSubject(Guid? subject, string action) =>
        subject ?? throw new InvalidOperationException($"Cannot {action}: the application is not about a registry item.");
}
