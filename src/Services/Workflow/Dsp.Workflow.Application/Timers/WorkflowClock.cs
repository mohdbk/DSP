using Dsp.Platform.Application.Abstractions;
using Dsp.Platform.Application.Messaging;
using Dsp.Platform.Domain;
using Dsp.Workflow.Application.Abstractions;
using Dsp.Workflow.Domain.Timers;

namespace Dsp.Workflow.Application.Timers;

/// <summary>One tick of the workflow clock: fires due timers and applies task SLAs (warnings, escalations).</summary>
public sealed record WorkflowClockTickCommand : ICommand<WorkflowClockTick>;

public sealed record WorkflowClockTick(int TimersFired, int TasksUpdated);

internal sealed class WorkflowClockTickHandler(
    IWorkflowTimerRepository timers, IHumanTaskRepository tasks, IWorkflowEngine engine, IUnitOfWork uow, TimeProvider clock)
    : ICommandHandler<WorkflowClockTickCommand, WorkflowClockTick>
{
    public async Task<Result<WorkflowClockTick>> Handle(WorkflowClockTickCommand command, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();

        // SLA first: an escalation is saved even if a timer below fails.
        var updated = 0;
        foreach (var task in await tasks.ListSlaDueAsync(now, 200, cancellationToken))
        {
            updated += task.ApplySla(now) ? 1 : 0;
        }

        await uow.SaveChangesAsync(cancellationToken);

        // Claim each timer before resuming, so another instance (or the next tick) never fires it twice.
        var fired = 0;
        foreach (var timer in await timers.ListDueAsync(now, 100, cancellationToken))
        {
            if (await timers.TryFireAsync(timer.Id, now, cancellationToken))
            {
                await engine.FireTimerAsync(timer.Id, cancellationToken);
                fired++;
            }
        }

        return new WorkflowClockTick(fired, updated);
    }
}

/// <summary>Schedules and cancels timers for engine activities (wait steps and time-outs).</summary>
public sealed record ScheduleTimerCommand(Guid TimerId, Guid ApplicationId, string WorkflowInstanceId, string StepId, TimerKind Kind, DateTimeOffset DueAt)
    : ICommand<Unit>;

internal sealed class ScheduleTimerHandler(IWorkflowTimerRepository timers, IUnitOfWork uow, TimeProvider clock) : ICommandHandler<ScheduleTimerCommand, Unit>
{
    public async Task<Result<Unit>> Handle(ScheduleTimerCommand c, CancellationToken cancellationToken)
    {
        if (await timers.GetAsync(c.TimerId, cancellationToken) is null)
        {
            timers.Add(WorkflowTimer.Schedule(c.TimerId, c.ApplicationId, c.WorkflowInstanceId, c.StepId, c.Kind, c.DueAt, clock.GetUtcNow()));
            await uow.SaveChangesAsync(cancellationToken);
        }

        return Unit.Value;
    }
}

public sealed record CancelTimerCommand(Guid TimerId) : ICommand<Unit>;

internal sealed class CancelTimerHandler(IWorkflowTimerRepository timers, IUnitOfWork uow, TimeProvider clock) : ICommandHandler<CancelTimerCommand, Unit>
{
    public async Task<Result<Unit>> Handle(CancelTimerCommand c, CancellationToken cancellationToken)
    {
        if (await timers.GetAsync(c.TimerId, cancellationToken) is { IsPending: true } timer)
        {
            timer.Cancel(clock.GetUtcNow());
            await uow.SaveChangesAsync(cancellationToken);
        }

        return Unit.Value;
    }
}
