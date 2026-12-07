using Dsp.Workflow.Domain.Processes;
using Dsp.Workflow.Domain.Timers;
using Elsa.Workflows;
using Elsa.Workflows.Attributes;
using Elsa.Workflows.Models;

namespace Dsp.Workflow.Infrastructure.Engine.Activities;

[Activity("Dsp", "DSP", "Waits until the applicant has paid (Payments.PaymentCompleted).", DisplayName = "Wait for payment")]
public class WaitForPayment : Activity
{
    protected override ValueTask ExecuteAsync(ActivityExecutionContext context)
    {
        var applicationId = WorkflowInputs.ApplicationId(context).ToString();
        context.CreateBookmark(new PaymentCompletedStimulus(applicationId), OnResumeAsync, includeActivityInstanceId: false);
        return ValueTask.CompletedTask;
    }

    private static ValueTask OnResumeAsync(ActivityExecutionContext context) => context.CompleteActivityAsync();
}

[Activity("Dsp", "DSP", "Waits until the citizen corrects and resubmits the application (optionally with a time-out).", DisplayName = "Wait for resubmission")]
public class WaitForResubmission : Activity
{
    [Input(Description = "Optional time-out as JSON {\"amount\":10,\"unit\":\"workingDays\"}: leave through TimedOut when it passes.")]
    public Input<string?> Timeout { get; set; } = default!;

    protected override async ValueTask ExecuteAsync(ActivityExecutionContext context)
    {
        var applicationId = WorkflowInputs.ApplicationId(context).ToString();
        context.CreateBookmark(new ResubmissionStimulus(applicationId), OnResumeAsync, includeActivityInstanceId: false);
        if (StepTimers.ParseDuration(context.Get(Timeout)) is { } timeout)
        {
            await StepTimers.ScheduleAsync(context, timeout, TimerKind.Timeout, OnTimedOutAsync);
        }
    }

    private static async ValueTask OnResumeAsync(ActivityExecutionContext context)
    {
        await StepTimers.CancelAsync(context);
        await context.CompleteActivityAsync();
    }

    private static ValueTask OnTimedOutAsync(ActivityExecutionContext context) => context.CompleteActivityWithOutcomesAsync(StepPorts.TimedOut);
}

/// <summary>Waits for a period (calendar or working time), then continues. Compiled from a DSP process "wait" step.</summary>
[Activity("Dsp", "DSP", "Waits for a period (hours, days, working hours or working days), then continues.", DisplayName = "Wait")]
public class DspWait : Activity
{
    [Input(Description = "How long, as JSON {\"amount\":3,\"unit\":\"workingDays\"}.")]
    public Input<string> Duration { get; set; } = new("""{"amount":1,"unit":"days"}""");

    [Input(Description = "Set by the process compiler: enclosing parallel branches, outermost first. Skipped when one was abandoned.")]
    public Input<ICollection<string>?> BranchPath { get; set; } = default!;

    protected override async ValueTask ExecuteAsync(ActivityExecutionContext context)
    {
        if (BranchDecisions.IsAbandoned(context.WorkflowExecutionContext, context.Get(BranchPath)))
        {
            await context.CompleteActivityAsync();
            return;
        }

        var duration = StepTimers.ParseDuration(context.Get(Duration)) ?? throw new InvalidOperationException("The wait step has no duration.");
        await StepTimers.ScheduleAsync(context, duration, TimerKind.Wait, OnElapsedAsync);
    }

    // Bookmark callbacks must be named methods of the activity: Elsa stores and resolves them by name.
    private static ValueTask OnElapsedAsync(ActivityExecutionContext context) => context.CompleteActivityAsync();

    /// <summary>The enclosing parallel block no longer needs this branch.</summary>
    internal static async Task RetireAsync(ActivityExecutionContext context)
    {
        await StepTimers.CancelAsync(context);
        await context.CompleteActivityAsync();
    }
}
