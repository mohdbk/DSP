using System.Text.Json;
using Dsp.Platform.Application.Messaging;
using Dsp.Platform.Domain.Localization;
using Dsp.Workflow.Application.Abstractions;
using Dsp.Workflow.Application.Tasks;
using Dsp.Workflow.Domain.Tasks;
using Elsa.Workflows;
using Elsa.Workflows.Attributes;
using Elsa.Workflows.Models;
using Elsa.Workflows.UIHints;
using Microsoft.Extensions.DependencyInjection;

namespace Dsp.Workflow.Infrastructure.Engine.Activities;

/// <summary>
/// Puts a task in the back-office inbox (for members of <see cref="Queue"/>) and suspends the workflow until an officer
/// completes it. The chosen outcome becomes the activity's outcome port (flowcharts branch on it) and the
/// <see cref="Outcome"/>/<see cref="Note"/> outputs (structured workflows read them).
/// </summary>
[Activity("Dsp", "DSP", "Creates a task in the back-office inbox and waits for an officer's decision.", DisplayName = "Human task")]
public class HumanTask : Activity
{
    /// <summary>Activity-instance property holding the inbox task id (read by <see cref="CancelledTaskCleanup"/>).</summary>
    public const string TaskIdProperty = "DspTaskId";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    [Input(Description = "Task title per language as JSON, e.g. {\"ar\":\"مراجعة الطلب\",\"en\":\"Review application\"}. Plain text is taken as the default language.",
        UIHint = InputUIHints.JsonEditor)]
    public Input<string> Title { get; set; } = new("""{"ar":"مراجعة الطلب","en":"Review application"}""");

    [Input(Description = "Instructions for the officer per language as JSON ({\"<language>\":\"<text>\"}).", UIHint = InputUIHints.JsonEditor)]
    public Input<string?> Instructions { get; set; } = default!;

    [Input(Description = "Role code whose members can claim and complete the task.")]
    public Input<string> Queue { get; set; } = new("officer");

    [Input(Description = "Outcome codes. Each becomes an outgoing port.", UIHint = InputUIHints.DynamicOutcomes)]
    public Input<ICollection<string>> Outcomes { get; set; } = new(new List<string> { "Approve", "Reject" });

    [Input(
        Description = "Optional outcome details as JSON: [{\"code\":\"Reject\",\"label\":{\"ar\":\"رفض\",\"en\":\"Reject\"},\"requiresNote\":true,\"style\":\"danger\"}]",
        UIHint = InputUIHints.JsonEditor)]
    public Input<string?> OutcomeDetails { get; set; } = default!;

    [Input(Description = "Legacy SLA in calendar hours; sets the task's due date.")]
    public Input<int?> DueInHours { get; set; } = default!;

    [Input(Description = "Optional SLA as JSON {\"due\":{\"amount\":2,\"unit\":\"workingDays\"},\"warnBefore\":{…},\"escalateTo\":\"supervisor\"}.")]
    public Input<string?> Sla { get; set; } = default!;

    [Input(Description = "Optional assignment rule as JSON {\"rule\":\"sameOfficerAs\",\"step\":\"review\"} (queue, sameOfficerAs or leaderOf).")]
    public Input<string?> Assignment { get; set; } = default!;

    [Input(Description = "Optional time-out as JSON {\"amount\":5,\"unit\":\"workingDays\"}: the task is cancelled and the activity leaves through TimedOut.")]
    public Input<string?> Timeout { get; set; } = default!;

    [Input(Description = "Set by the process compiler inside parallel branches: the branch whose vote this decision is.")]
    public Input<string?> BranchKey { get; set; } = default!;

    [Input(Description = "Set by the process compiler: every enclosing parallel branch, outermost first. Skipped when one was abandoned.")]
    public Input<ICollection<string>?> BranchPath { get; set; } = default!;

    [Output(Description = "The outcome code the officer chose.")]
    public Output<string> Outcome { get; set; } = default!;

    [Output(Description = "The officer's note, if any.")]
    public Output<string?> Note { get; set; } = default!;

    protected override async ValueTask ExecuteAsync(ActivityExecutionContext context)
    {
        if (BranchDecisions.IsAbandoned(context.WorkflowExecutionContext, context.Get(BranchPath)))
        {
            await context.CompleteActivityAsync(); // the parallel block no longer needs this branch
            return;
        }

        var taskId = Guid.CreateVersion7();
        var defaultLanguage = context.GetRequiredService<LanguageSettings>().Default;
        var outcomes = BuildOutcomes(context.Get(Outcomes) ?? [], context.Get(OutcomeDetails));
        var title = LocalizedInput.Parse(context.Get(Title), defaultLanguage);
        var instructions = LocalizedInput.Parse(context.Get(Instructions), defaultLanguage);
        var dueInHours = context.Get(DueInHours);
        var sla = StepTimers.ParseSla(context.Get(Sla));
        DateTimeOffset? dueAt = sla is not null ? await StepTimers.CalculateAsync(context, sla.Due)
            : dueInHours is > 0 ? DateTimeOffset.UtcNow.AddHours(dueInHours.Value) : null;
        DateTimeOffset? warnAt = sla?.WarnBefore is { } warn && dueAt is { } due ? await StepTimers.CalculateAsync(context, warn, before: due) : null;

        var command = new CreateHumanTaskCommand(
            taskId,
            WorkflowInputs.ApplicationId(context),
            WorkflowInputs.Get(context, WorkflowInputKeys.ReferenceNumber) ?? string.Empty,
            LocalizedText.FromJson(WorkflowInputs.Get(context, WorkflowInputKeys.ServiceName)),
            title.IsEmpty ? LocalizedText.Of((defaultLanguage, "Task")) : title,
            instructions.IsEmpty ? null : instructions,
            context.Get(Queue) ?? "officer",
            outcomes,
            context.WorkflowExecutionContext.Id,
            dueAt,
            warnAt,
            sla?.EscalateTo,
            context.Activity.Id,
            StepTimers.ParseAssignment(context.Get(Assignment)),
            WorkflowInputs.Get(context, WorkflowInputKeys.ServiceCode),
            ApplicantOf(context));

        await using (var scope = context.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope())
        {
            var handler = scope.ServiceProvider.GetRequiredService<ICommandHandler<CreateHumanTaskCommand, Unit>>();
            var result = await handler.Handle(command, context.CancellationToken);
            if (result.IsFailure)
            {
                throw new InvalidOperationException($"Could not create the human task: {result.Error.Description}");
            }
        }

        context.SetProperty(TaskIdProperty, taskId.ToString());
        context.CreateBookmark(new HumanTaskStimulus(taskId.ToString()), OnCompletedAsync, includeActivityInstanceId: false);
        if (StepTimers.ParseDuration(context.Get(Timeout)) is { } timeout)
        {
            await StepTimers.ScheduleAsync(context, timeout, Dsp.Workflow.Domain.Timers.TimerKind.Timeout, OnTimedOutAsync);
        }
    }

    /// <summary>No decision in time: cancel the inbox task and continue through TimedOut (counted as this branch's decision).</summary>
    private async ValueTask OnTimedOutAsync(ActivityExecutionContext context)
    {
        var taskId = Guid.Parse(context.GetProperty<string>(TaskIdProperty)!);
        await using (var scope = context.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope())
        {
            if (await scope.ServiceProvider.GetRequiredService<IHumanTaskRepository>().GetAsync(taskId, context.CancellationToken) is { } task)
            {
                task.TimeOut(DateTimeOffset.UtcNow);
                await scope.ServiceProvider.GetRequiredService<Dsp.Platform.Application.Abstractions.IUnitOfWork>().SaveChangesAsync(context.CancellationToken);
            }
        }

        context.Set(Outcome, Dsp.Workflow.Domain.Processes.StepPorts.TimedOut);
        if (context.Get(BranchKey) is { Length: > 0 } branchKey)
        {
            BranchDecisions.Record(context.WorkflowExecutionContext, branchKey, Dsp.Workflow.Domain.Processes.StepPorts.TimedOut, null);
        }

        await context.CompleteActivityWithOutcomesAsync(Dsp.Workflow.Domain.Processes.StepPorts.TimedOut);
    }

    /// <summary>The decision is read from the task store (the source of truth), not from the resume payload.</summary>
    private async ValueTask OnCompletedAsync(ActivityExecutionContext context)
    {
        await StepTimers.CancelAsync(context);
        var taskId = Guid.Parse(context.GetProperty<string>(TaskIdProperty)!);

        await using var scope = context.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();
        var task = await scope.ServiceProvider.GetRequiredService<IHumanTaskRepository>().GetAsync(taskId, context.CancellationToken)
            ?? throw new InvalidOperationException($"Human task {taskId} no longer exists.");

        if (task.Status != HumanTaskStatus.Completed || task.Outcome is null)
        {
            throw new InvalidOperationException($"Human task {taskId} was resumed but is {task.Status}.");
        }

        context.Set(Outcome, task.Outcome);
        context.Set(Note, task.Note);
        context.WorkflowExecutionContext.Properties[WorkflowProperties.LastTaskNote] = task.Note ?? string.Empty;
        // The decision's reasons and fields to correct travel with the note to the next status that includes it.
        context.WorkflowExecutionContext.Properties[WorkflowProperties.LastTaskReasons] = JsonSerializer.Serialize(task.Reasons, Json);
        context.WorkflowExecutionContext.Properties[WorkflowProperties.LastTaskCorrectionFields] = JsonSerializer.Serialize(task.CorrectionFields, Json);
        if (context.Get(BranchKey) is { Length: > 0 } branchKey)
        {
            BranchDecisions.Record(context.WorkflowExecutionContext, branchKey, task.Outcome, task.Note);
        }
        await context.CompleteActivityWithOutcomesAsync(task.Outcome);
    }

    /// <summary>
    /// Ends a waiting task whose parallel branch is no longer needed: cancels the inbox task and completes the activity
    /// without a decision (no outgoing arrow), so its branch simply ends.
    /// </summary>
    internal static async Task RetireAsync(ActivityExecutionContext context)
    {
        await StepTimers.CancelAsync(context);
        if (context.Properties.TryGetValue(TaskIdProperty, out var raw) && Guid.TryParse(raw?.ToString(), out var taskId))
        {
            await using var scope = context.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();
            var tasks = scope.ServiceProvider.GetRequiredService<IHumanTaskRepository>();
            if (await tasks.GetAsync(taskId, context.CancellationToken) is { Status: HumanTaskStatus.Open or HumanTaskStatus.Claimed } task)
            {
                task.Cancel(DateTimeOffset.UtcNow);
                await scope.ServiceProvider.GetRequiredService<Dsp.Platform.Application.Abstractions.IUnitOfWork>().SaveChangesAsync(context.CancellationToken);
            }
        }

        await context.CompleteActivityAsync();
    }

    private static List<TaskOutcome> BuildOutcomes(ICollection<string> codes, string? detailsJson)
    {
        var details = string.IsNullOrWhiteSpace(detailsJson)
            ? []
            : JsonSerializer.Deserialize<List<OutcomeDetail>>(detailsJson, Json) ?? [];

        var allCodes = codes.Concat(details.Select(d => d.Code)).Where(c => !string.IsNullOrWhiteSpace(c)).Distinct(StringComparer.OrdinalIgnoreCase);
        return [.. allCodes.Select(code =>
        {
            var d = details.FirstOrDefault(x => string.Equals(x.Code, code, StringComparison.OrdinalIgnoreCase));
            var label = d?.Label is { IsEmpty: false } l ? l : LocalizedText.Of(("en", code));
            return new TaskOutcome(code, label, d?.RequiresNote ?? false, d?.Style ?? "secondary",
                string.IsNullOrWhiteSpace(d?.ReasonList) ? null : d.ReasonList, d?.ReasonsRequired ?? false, d?.SelectFields ?? false);
        })];
    }

    private sealed record OutcomeDetail(string Code, LocalizedText? Label, bool? RequiresNote, string? Style, string? ReasonList, bool? ReasonsRequired, bool? SelectFields);

    /// <summary>Who the task is about: the organisation for an application made on its behalf, otherwise the applicant.</summary>
    private static LocalizedText? ApplicantOf(ActivityExecutionContext context)
    {
        foreach (var key in new[] { WorkflowInputKeys.OrganizationName, WorkflowInputKeys.ApplicantName })
        {
            if (WorkflowInputs.Get(context, key) is { Length: > 0 } json)
            {
                try
                {
                    if (LocalizedText.FromJson(json) is { IsEmpty: false } name)
                    {
                        return name;
                    }
                }
                catch (System.Text.Json.JsonException)
                {
                    return LocalizedText.Of(("en", json));
                }
            }
        }

        return null;
    }
}
