using SetApplicationStatusMessage = Dsp.Contracts.Workflow.SetApplicationStatus;
using System.Text.Json;
using Dsp.Contracts.Workflow;
using Dsp.Workflow.Domain.Tasks;
using Elsa.Workflows;
using Elsa.Workflows.Attributes;
using Elsa.Workflows.Models;
using Elsa.Workflows.UIHints;

namespace Dsp.Workflow.Infrastructure.Engine.Activities;

[Activity("Dsp", "DSP", "Sets the application's status, shown to the citizen and in the back office.", DisplayName = "Set application status")]
public class SetApplicationStatus : CodeActivity
{
    public static readonly string[] Statuses = ["Submitted", "PendingPayment", "UnderReview", "ReturnedForCorrection", "Approved", "Rejected", "Cancelled"];

    [Input(Description = "The new status.", UIHint = InputUIHints.DropDown, Options = new[] { "Submitted", "PendingPayment", "UnderReview", "ReturnedForCorrection", "Approved", "Rejected", "Cancelled" })]
    public Input<string> Status { get; set; } = default!;

    [Input(Description = "Optional note shown in the application history (e.g. the rejection reason).", UIHint = InputUIHints.MultiLine)]
    public Input<string?> Note { get; set; } = default!;

    [Input(Description = "When no note is given, use the note of the most recently completed human task (e.g. the rejection reason).")]
    public Input<bool> IncludeTaskNote { get; set; } = new(false);

    [Input(Description = "The process's own status under this stage, as JSON (code, internal and external names); empty = the stage's standard name.")]
    public Input<string?> StatusLabel { get; set; } = new((string?)null);

    protected override async ValueTask ExecuteAsync(ActivityExecutionContext context)
    {
        var status = context.Get(Status) ?? string.Empty;
        if (!Statuses.Contains(status))
        {
            throw new InvalidOperationException($"'{status}' is not a valid application status.");
        }

        var note = context.Get(Note);
        var includeTask = context.Get(IncludeTaskNote);
        var properties = context.WorkflowExecutionContext.Properties;
        if (string.IsNullOrWhiteSpace(note) && includeTask && properties.TryGetValue(WorkflowProperties.LastTaskNote, out var lastNote))
        {
            note = lastNote?.ToString();
        }

        // The officer's structured decision (reasons, fields to correct) travels with the task note.
        var reasons = includeTask ? Read<List<TaskReason>>(properties, WorkflowProperties.LastTaskReasons) : null;
        var fields = includeTask && status == "ReturnedForCorrection" ? Read<List<string>>(properties, WorkflowProperties.LastTaskCorrectionFields) : null;

        await ActivityMessaging.PublishAsync(context, new SetApplicationStatusMessage(
            Guid.NewGuid(),
            WorkflowInputs.ApplicationId(context),
            status,
            string.IsNullOrWhiteSpace(note) ? null : note,
            $"workflow:{context.WorkflowExecutionContext.Id}",
            DateTimeOffset.UtcNow,
            reasons is { Count: > 0 } ? [.. reasons.Select(r => new DecisionReason(r.Code, r.Label.Values))] : null,
            fields is { Count: > 0 } ? fields : null,
            ReadLabel(context.Get(StatusLabel))));
    }

    private static ApplicationStatusLabel? ReadLabel(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<ApplicationStatusLabel>(json, Json);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static T? Read<T>(IDictionary<string, object> properties, string key) where T : class
    {
        if (!properties.TryGetValue(key, out var raw) || raw?.ToString() is not { Length: > 0 } json)
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<T>(json, Json);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
}
