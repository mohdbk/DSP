using System.Text.Json;
using Dsp.Workflow.Domain.Processes;
using Elsa.Extensions;
using Elsa.Workflows;
using Elsa.Workflows.Activities.Flowchart.Attributes;
using Elsa.Workflows.Attributes;
using Elsa.Workflows.Models;

namespace Dsp.Workflow.Infrastructure.Engine.Activities;

/// <summary>
/// A compiled parallel block (a DSP <see cref="ParallelStep"/> with its <see cref="JoinStep"/>): runs every branch at once,
/// applies the join rule as branches finish and leaves through "Done", or "Approved" / "Rejected" in vote mode.
/// <para>
/// Branches no longer needed are <b>retired</b> rather than cancelled through Elsa (cancelling a waiting activity inside a
/// nested flowchart makes the flowchart try to continue from it): their branch keys are marked abandoned, their open inbox
/// tasks are cancelled, and their waiting tasks are completed so the branch flowcharts simply end. Anything else that would
/// run in an abandoned branch (tasks, notifications) sees the mark and does nothing. The block continues once every branch
/// has ended, through the outcome decided when the rule was met.
/// </para>
/// </summary>
[Activity("Dsp", "DSP", "Runs branches in parallel and continues according to a join rule.", DisplayName = "Parallel block")]
[FlowNode(StepPorts.Done, StepPorts.Approved, StepPorts.Rejected)]
public class DspParallel : Activity
{
    private const string FinishedProperty = "dsp:parallel:finished";
    private const string DecidedProperty = "dsp:parallel:decided";
    private const string OutcomeProperty = "dsp:parallel:outcome";

    /// <summary>One sub-flowchart per branch, in the same order as <see cref="BranchKeys"/>.</summary>
    [Port]
    public ICollection<IActivity> Branches { get; set; } = [];

    /// <summary>"parallelId/branchId" per branch; officer decisions are recorded under these keys.</summary>
    [Input]
    public Input<ICollection<string>> BranchKeys { get; set; } = new(new List<string>());

    /// <summary>all | any | count | vote.</summary>
    [Input]
    public Input<string> Mode { get; set; } = new("all");

    [Input]
    public Input<int?> Count { get; set; } = default!;

    [Input]
    public Input<ICollection<string>> ApproveOutcomes { get; set; } = new(new List<string>());

    /// <summary>Vote: approvals needed (null = every branch).</summary>
    [Input]
    public Input<int?> Required { get; set; } = default!;

    protected override async ValueTask ExecuteAsync(ActivityExecutionContext context)
    {
        // A loop can run the block again: forget decisions recorded in a previous round.
        foreach (var key in context.Get(BranchKeys) ?? [])
        {
            context.WorkflowExecutionContext.Properties.Remove(BranchDecisions.PropertyFor(key));
            context.WorkflowExecutionContext.Properties.Remove("dsp:abandoned:" + key);
        }

        context.SetProperty(FinishedProperty, new List<string>());
        context.SetProperty(DecidedProperty, false);
        context.SetProperty(OutcomeProperty, string.Empty);

        if (Branches.Count == 0)
        {
            await context.CompleteActivityWithOutcomesAsync(StepPorts.Done);
            return;
        }

        foreach (var branch in Branches)
        {
            await context.ScheduleActivityAsync(branch, OnBranchCompletedAsync);
        }
    }

    private async ValueTask OnBranchCompletedAsync(ActivityCompletedContext completed)
    {
        var context = completed.TargetContext;
        var keys = (context.Get(BranchKeys) ?? []).ToList();
        var index = Branches.ToList().FindIndex(b => b.Id == completed.ChildContext.Activity.Id);
        var finished = context.GetProperty<List<string>>(FinishedProperty) ?? [];
        if (index >= 0 && index < keys.Count && !finished.Contains(keys[index]))
        {
            finished.Add(keys[index]);
        }

        context.SetProperty(FinishedProperty, finished);

        if (!context.GetProperty<bool>(DecidedProperty))
        {
            var outcome = Decide(context, keys, finished);
            if (outcome is null)
            {
                return; // keep waiting
            }

            context.SetProperty(DecidedProperty, true);
            context.SetProperty(OutcomeProperty, outcome);
            var abandoned = keys.Except(finished).ToList();
            foreach (var key in abandoned)
            {
                BranchDecisions.Abandon(context.WorkflowExecutionContext, key);
            }

            await RetireWaitingTasksAsync(context);
        }

        if (finished.Count >= keys.Count && !context.IsCompleted)
        {
            await context.CompleteActivityWithOutcomesAsync(context.GetProperty<string>(OutcomeProperty)!);
        }
    }

    /// <summary>The port to leave through, or null to keep waiting.</summary>
    private string? Decide(ActivityExecutionContext context, IReadOnlyList<string> keys, IReadOnlyList<string> finished)
    {
        var total = keys.Count;
        switch ((context.Get(Mode) ?? "all").ToLowerInvariant())
        {
            case "any":
                return StepPorts.Done;
            case "count":
                return finished.Count >= Math.Clamp(context.Get(Count) ?? total, 1, total) ? StepPorts.Done : null;
            case "vote":
                var approve = (context.Get(ApproveOutcomes) ?? []).ToHashSet(StringComparer.OrdinalIgnoreCase);
                var required = Math.Clamp(context.Get(Required) ?? total, 1, total);
                var decisions = finished.Select(key => (Key: key, Decision: BranchDecisions.Read(context.WorkflowExecutionContext, key))).ToList();
                var approvals = decisions.Count(d => d.Decision?.Outcome is { } o && approve.Contains(o));
                var remaining = total - finished.Count;
                if (approvals >= required)
                {
                    return StepPorts.Approved;
                }

                if (approvals + remaining < required)
                {
                    // Carry the rejection reasons to the next status step (see SetApplicationStatus.IncludeTaskNote).
                    var notes = decisions
                        .Where(d => d.Decision is { } dec && !approve.Contains(dec.Outcome) && !string.IsNullOrWhiteSpace(dec.Note))
                        .Select(d => d.Decision!.Note!.Trim());
                    context.WorkflowExecutionContext.Properties[WorkflowProperties.LastTaskNote] = string.Join(Environment.NewLine, notes);
                    return StepPorts.Rejected;
                }

                return null;
            default:
                return finished.Count >= total ? StepPorts.Done : null;
        }
    }

    /// <summary>Cancels the inbox tasks still open below this block and completes their activities, deepest first.</summary>
    private static async Task RetireWaitingTasksAsync(ActivityExecutionContext context)
    {
        bool IsBelow(ActivityExecutionContext c)
        {
            for (var p = c.ParentActivityExecutionContext; p is not null; p = p.ParentActivityExecutionContext)
            {
                if (p == context)
                {
                    return true;
                }
            }

            return false;
        }

        var waiting = context.WorkflowExecutionContext.ActivityExecutionContexts
            .Where(c => c.Activity is HumanTask or DspWait && !c.IsCompleted && IsBelow(c))
            .ToList();
        foreach (var waiter in waiting)
        {
            await (waiter.Activity is HumanTask ? HumanTask.RetireAsync(waiter) : DspWait.RetireAsync(waiter));
        }
    }
}

/// <summary>The last officer decision taken in each parallel branch (stored in the workflow instance's properties).</summary>
public static class BranchDecisions
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public sealed record Decision(string Outcome, string? Note);

    public static string PropertyFor(string branchKey) => "dsp:branch:" + branchKey;

    public static void Record(WorkflowExecutionContext workflow, string branchKey, string outcome, string? note) =>
        workflow.Properties[PropertyFor(branchKey)] = JsonSerializer.Serialize(new Decision(outcome, note), Json);

    /// <summary>Marks a branch as no longer needed: its remaining tasks and notifications are skipped.</summary>
    public static void Abandon(WorkflowExecutionContext workflow, string branchKey) =>
        workflow.Properties["dsp:abandoned:" + branchKey] = true;

    /// <summary>True when any branch in <paramref name="branchPath"/> (outermost first) was abandoned.</summary>
    public static bool IsAbandoned(WorkflowExecutionContext workflow, IEnumerable<string>? branchPath) =>
        branchPath?.Any(key => workflow.Properties.TryGetValue("dsp:abandoned:" + key, out var v) && string.Equals(v?.ToString(), "true", StringComparison.OrdinalIgnoreCase)) == true;

    public static Decision? Read(WorkflowExecutionContext workflow, string branchKey) =>
        workflow.Properties.TryGetValue(PropertyFor(branchKey), out var raw) && raw?.ToString() is { Length: > 0 } json
            ? JsonSerializer.Deserialize<Decision>(json, Json)
            : null;
}
