using Dsp.Platform.Domain.Localization;
using Dsp.Workflow.Application.Abstractions;
using Elsa.Workflows;
using Elsa.Workflows.Attributes;
using Elsa.Workflows.Models;
using Elsa.Workflows.UIHints;
using Dsp.Contracts.Registry;
using SendNotificationMessage = Dsp.Contracts.Notifications.SendNotification;

namespace Dsp.Workflow.Infrastructure.Engine.Activities;

[Activity("Dsp", "DSP", "Sends a multi-language notification to the applicant or the organisation's representatives (in-app, email/SMS when available).", DisplayName = "Send notification")]
public class SendNotification : CodeActivity
{
    [Input(Description = "Title per language as JSON, e.g. {\"ar\":\"…\",\"en\":\"…\"}.", UIHint = InputUIHints.JsonEditor)]
    public Input<string> Title { get; set; } = default!;

    [Input(Description = "Message per language as JSON, e.g. {\"ar\":\"…\",\"en\":\"…\"}.", UIHint = InputUIHints.JsonEditor)]
    public Input<string> Body { get; set; } = default!;

    [Input(Description = "Notification type code (managed in the back office: icon, tone, email/SMS). Unknown or inactive types fall back to \"General\".", DefaultValue = "General")]
    // Not named "Type": that would collide with Activity.Type ("type" in Elsa's JSON) and make the activity unserialisable.
    public Input<string> NotificationType { get; set; } = new("General");

    [Input(Description = "applicant, or representatives (every active representative of the organisation applied for; the applicant when there is none).", DefaultValue = "applicant")]
    public Input<string> Audience { get; set; } = new("applicant");

    [Input(Description = "Set by the process compiler: enclosing parallel branches, outermost first. Skipped when one was abandoned.")]
    public Input<ICollection<string>?> BranchPath { get; set; } = default!;

    protected override async ValueTask ExecuteAsync(ActivityExecutionContext context)
    {
        if (BranchDecisions.IsAbandoned(context.WorkflowExecutionContext, context.Get(BranchPath)))
        {
            return;
        }

        var defaultLanguage = context.GetRequiredService<LanguageSettings>().Default;
        var type = string.IsNullOrWhiteSpace(context.Get(NotificationType)) ? "General" : context.Get(NotificationType)!.Trim();
        var organizationId = WorkflowInputs.Get(context, WorkflowInputKeys.OrganizationId);
        if (string.Equals(context.Get(Audience), "representatives", StringComparison.OrdinalIgnoreCase) && Guid.TryParse(organizationId, out var orgId))
        {
            await ActivityMessaging.PublishAsync(context, new NotifyOrganizationRepresentatives(
                Guid.NewGuid(),
                orgId,
                LocalizedInput.Parse(context.Get(Title), defaultLanguage).Values,
                LocalizedInput.Parse(context.Get(Body), defaultLanguage).Values,
                type,
                WorkflowInputs.ApplicationId(context),
                WorkflowInputs.Get(context, WorkflowInputKeys.ReferenceNumber),
                DateTimeOffset.UtcNow));
            return;
        }

        var email = WorkflowInputs.Get(context, WorkflowInputKeys.ApplicantEmail);
        await ActivityMessaging.PublishAsync(context, new SendNotificationMessage(
            Guid.NewGuid(),
            WorkflowInputs.Required(context, WorkflowInputKeys.ApplicantUserId),
            string.IsNullOrWhiteSpace(email) ? null : email,
            null,
            LocalizedInput.Parse(context.Get(Title), defaultLanguage).Values,
            LocalizedInput.Parse(context.Get(Body), defaultLanguage).Values,
            WorkflowInputs.ApplicationId(context),
            WorkflowInputs.Get(context, WorkflowInputKeys.ReferenceNumber),
            type));
    }
}
