using System.Text.Json;
using Dsp.Platform.Application.Abstractions;
using Dsp.Platform.Application.Messaging;
using Dsp.Workflow.Application.Abstractions;
using Dsp.Workflow.Application.Timers;
using Dsp.Workflow.Domain.Processes;
using Dsp.Workflow.Domain.Timers;
using Elsa.Workflows;
using Elsa.Workflows.Models;
using Microsoft.Extensions.DependencyInjection;

namespace Dsp.Workflow.Infrastructure.Engine.Activities;

/// <summary>Resumes the activity waiting on a timer (see <see cref="StepTimers"/>).</summary>
public sealed record TimerStimulus(string TimerId);

/// <summary>
/// Timers for activities: a wait step or a time-out next to another bookmark (payment, resubmission, task decision). The
/// due time is computed with the working calendar and stored as a <see cref="WorkflowTimer"/>; the workflow clock fires it.
/// Whichever bookmark resumes first completes the activity (Elsa then drops the other bookmark) and the timer is cancelled.
/// </summary>
internal static class StepTimers
{
    public const string BookmarkName = "Dsp.Timer";
    private const string TimerIdProperty = "DspTimerId";

    public static ProcessDuration? ParseDuration(string? json) =>
        string.IsNullOrWhiteSpace(json) ? null : JsonSerializer.Deserialize<ProcessDuration>(json, ProcessJson.Options);

    public static TaskSla? ParseSla(string? json) =>
        string.IsNullOrWhiteSpace(json) ? null : JsonSerializer.Deserialize<TaskSla>(json, ProcessJson.Options);

    public static TaskAssignment? ParseAssignment(string? json) =>
        string.IsNullOrWhiteSpace(json) ? null : JsonSerializer.Deserialize<TaskAssignment>(json, ProcessJson.Options);

    public static string? ToJson(object? value) => value is null ? null : JsonSerializer.Serialize(value, ProcessJson.Options);

    /// <summary>The moment <paramref name="duration"/> after now (or before <paramref name="before"/>), per the working calendar.</summary>
    public static async Task<DateTimeOffset> CalculateAsync(ActivityExecutionContext context, ProcessDuration duration, DateTimeOffset? before = null)
    {
        await using var scope = context.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();
        var calendar = await scope.ServiceProvider.GetRequiredService<IWorkingCalendarRepository>().GetOrCreateAsync(context.CancellationToken);
        return before is { } end ? calendar.Subtract(end, duration) : calendar.Add(DateTimeOffset.UtcNow, duration);
    }

    /// <param name="callback">A named method of the activity (Elsa resolves bookmark callbacks by name; lambdas do not survive).</param>
    public static async Task ScheduleAsync(ActivityExecutionContext context, ProcessDuration duration, TimerKind kind, ExecuteActivityDelegate callback)
    {
        var timerId = Guid.CreateVersion7();
        var dueAt = await CalculateAsync(context, duration);
        await using (var scope = context.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope())
        {
            var result = await scope.ServiceProvider.GetRequiredService<ICommandHandler<ScheduleTimerCommand, Unit>>().Handle(
                new ScheduleTimerCommand(timerId, WorkflowInputs.ApplicationId(context), context.WorkflowExecutionContext.Id, context.Activity.Id, kind, dueAt),
                context.CancellationToken);
            if (result.IsFailure)
            {
                throw new InvalidOperationException($"Could not schedule the timer: {result.Error.Description}");
            }
        }

        context.SetProperty(TimerIdProperty, timerId.ToString());
        context.CreateBookmark(new CreateBookmarkArgs
        {
            Stimulus = new TimerStimulus(timerId.ToString()),
            Callback = callback,
            BookmarkName = BookmarkName,
            IncludeActivityInstanceId = false,
        });
    }

    /// <summary>Cancels the activity's pending timer, if any (call when it finished another way).</summary>
    public static async Task CancelAsync(ActivityExecutionContext context)
    {
        if (!context.Properties.TryGetValue(TimerIdProperty, out var raw) || !Guid.TryParse(raw?.ToString(), out var timerId))
        {
            return;
        }

        await using var scope = context.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ICommandHandler<CancelTimerCommand, Unit>>().Handle(new CancelTimerCommand(timerId), context.CancellationToken);
    }
}
