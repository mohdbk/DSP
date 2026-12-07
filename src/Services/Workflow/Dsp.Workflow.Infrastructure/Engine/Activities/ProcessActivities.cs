using Dsp.Platform.Domain.Conditions;
using Microsoft.Extensions.DependencyInjection;
using System.Globalization;
using Dsp.Contracts.Workflow;
using Dsp.Workflow.Application.Abstractions;
using Dsp.Workflow.Domain.Processes;
using Elsa.Workflows;
using Elsa.Workflows.Activities.Flowchart.Attributes;
using Elsa.Workflows.Attributes;
using Elsa.Workflows.Helpers;
using Elsa.Workflows.Models;
using Elsa.Workflows.UIHints;

namespace Dsp.Workflow.Infrastructure.Engine.Activities;

/// <summary>
/// Branches on facts about the application, its form data and earlier decisions (see <see cref="ProcessFacts"/>):
/// one or several conditions combined with all/any. Compiled from a DSP process "condition" step. All inputs are
/// literals so the compiled definition stays plain, serialisable JSON.
/// </summary>
[Activity("Dsp", "DSP", "Branches on facts, form fields or earlier task outcomes, e.g. renewal/years greater than 1.", DisplayName = "Condition")]
[FlowNode(StepPorts.True, StepPorts.False)]
public class DspCondition : Activity
{
    [Input(Description = "The conditions as JSON [{\"fact\":\"field\",\"field\":\"renewal/years\",\"operator\":\"greaterThan\",\"value\":\"1\"}]. When empty, Fact/Operator/Value are used (process versions compiled before conditions were lists).")]
    public Input<string?> Conditions { get; set; } = default!;

    [Input(Description = "all or any.")]
    public Input<string> Match { get; set; } = new("all");

    [Input(Description = "Single-condition form (older compiled versions): fact code.")]
    public Input<string> Fact { get; set; } = new("fee");

    [Input(Description = "Single-condition form: operator.")]
    public Input<string> Operator { get; set; } = new("greaterThan");

    [Input(Description = "Single-condition form: value to compare with.")]
    public Input<string> Value { get; set; } = new("0");

    protected override async ValueTask ExecuteAsync(ActivityExecutionContext context)
    {
        var json = context.Get(Conditions);
        var conditions = string.IsNullOrWhiteSpace(json)
            ? [new ProcessCondition(context.Get(Fact) ?? "fee", ParseOperator(context.Get(Operator)), context.Get(Value))]
            : System.Text.Json.JsonSerializer.Deserialize<List<ProcessCondition>>(json, ProcessJson.Options) ?? [];
        var match = string.Equals(context.Get(Match), "any", StringComparison.OrdinalIgnoreCase) ? ConditionMatch.Any : ConditionMatch.All;

        var results = new List<bool>();
        foreach (var condition in conditions)
        {
            results.Add(ConditionEvaluator.Evaluate(await ActualAsync(context, condition), condition.Operator, condition.Value));
        }

        await context.CompleteActivityWithOutcomesAsync(ConditionEvaluator.Combine(results, match) ? StepPorts.True : StepPorts.False);
    }

    private static async Task<ConditionValue> ActualAsync(ActivityExecutionContext context, ProcessCondition condition)
    {
        var fact = ProcessFacts.Find(condition.Fact) ?? throw new InvalidOperationException($"Unknown fact '{condition.Fact}'.");
        switch (fact.Code)
        {
            case ProcessFacts.FieldFact:
                return await ApplicationData.ValueAsync(context, condition.Field ?? string.Empty);

            case ProcessFacts.StepResultFact:
                await using (var scope = context.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope())
                {
                    var answer = await scope.ServiceProvider.GetRequiredService<IStepResultStore>()
                        .GetAsync(WorkflowInputs.ApplicationId(context), condition.Step ?? string.Empty, context.CancellationToken);
                    return ApplicationData.ValueAt(answer, condition.Field ?? string.Empty);
                }

            case ProcessFacts.TaskOutcomeFact:
                await using (var scope = context.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope())
                {
                    var task = await scope.ServiceProvider.GetRequiredService<IHumanTaskRepository>()
                        .FindLatestForStepAsync(WorkflowInputs.ApplicationId(context), condition.Step ?? string.Empty, completedOnly: true, context.CancellationToken);
                    return new ConditionValue(task?.Outcome);
                }

            default:
                return new ConditionValue(WorkflowInputs.Get(context, fact.InputKey));
        }
    }

    public static ConditionOperator ParseOperator(string? value) =>
        Enum.TryParse<ConditionOperator>(value, ignoreCase: true, out var op) && Enum.IsDefined(op)
            ? op
            : throw new InvalidOperationException($"Unknown condition operator '{value}'.");

}

/// <summary>
/// Requests payment from the applicant and waits until it is completed; continues immediately when there is nothing to pay.
/// Compiled from a DSP process "payment" step. Resumed by the same stimulus as <see cref="WaitForPayment"/>.
/// </summary>
[Activity("Dsp", "DSP", "Requests payment and waits until the applicant has paid (skipped when the amount is zero).", DisplayName = "Collect payment")]
public class CollectPayment : Activity
{
    /// <summary>Bookmarks are named after <see cref="WaitForPayment"/> so one PaymentCompleted signal resumes either activity.</summary>
    public static readonly string BookmarkName = ActivityTypeNameHelper.GenerateTypeName<WaitForPayment>();

    [Input(Description = "Amount to charge. Defaults to the service fee the citizen applied under.")]
    public Input<decimal?> Amount { get; set; } = default!;

    [Input(Description = "ISO currency code. Defaults to the service currency.")]
    public Input<string?> Currency { get; set; } = default!;

    [Input(Description = "Path of a number in the application data to multiply the amount by (e.g. renewal/years for a fee per year).")]
    public Input<string?> QuantityField { get; set; } = default!;

    [Input(Description = "Optional time-out as JSON {\"amount\":7,\"unit\":\"days\"}: stop waiting and leave through TimedOut.")]
    public Input<string?> Timeout { get; set; } = default!;

    protected override async ValueTask ExecuteAsync(ActivityExecutionContext context)
    {
        var amount = context.Get(Amount)
            ?? (decimal.TryParse(WorkflowInputs.Get(context, WorkflowInputKeys.Fee), NumberStyles.Number, CultureInfo.InvariantCulture, out var fee) ? fee : 0m);
        if (context.Get(QuantityField) is { Length: > 0 } quantityField && await ApplicationData.NumberAsync(context, quantityField) is { } quantity)
        {
            if (quantity < 0)
            {
                throw new InvalidOperationException($"The application field '{quantityField}' cannot be negative.");
            }

            amount *= quantity;
        }

        if (amount <= 0)
        {
            await context.CompleteActivityAsync();
            return;
        }

        var currency = context.Get(Currency) is { Length: > 0 } c ? c : WorkflowInputs.Get(context, WorkflowInputKeys.Currency) ?? "AED";
        var applicationId = WorkflowInputs.ApplicationId(context);

        await ActivityMessaging.PublishAsync(context, PaymentRequests.Create(context, amount, currency));

        context.CreateBookmark(new CreateBookmarkArgs
        {
            Stimulus = new PaymentCompletedStimulus(applicationId.ToString()),
            Callback = OnPaidAsync,
            BookmarkName = BookmarkName,
            IncludeActivityInstanceId = false,
        });

        if (StepTimers.ParseDuration(context.Get(Timeout)) is { } timeout)
        {
            await StepTimers.ScheduleAsync(context, timeout, Dsp.Workflow.Domain.Timers.TimerKind.Timeout, OnTimedOutAsync);
        }
    }

    // Bookmark callbacks must be named methods of the activity: Elsa stores and resolves them by name.
    private static ValueTask OnTimedOutAsync(ActivityExecutionContext context) => context.CompleteActivityWithOutcomesAsync(StepPorts.TimedOut);

    private static async ValueTask OnPaidAsync(ActivityExecutionContext context)
    {
        await StepTimers.CancelAsync(context);
        await context.CompleteActivityAsync();
    }
}
