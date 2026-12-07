using Dsp.Platform.Application.Abstractions;
using Dsp.Workflow.Application.Abstractions;
using Dsp.Workflow.Domain.Tasks;
using Elsa.Mediator.Contracts;
using Elsa.Workflows.Notifications;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Dsp.Workflow.Infrastructure.Engine.Activities;

/// <summary>
/// When Elsa cancels a waiting <see cref="HumanTask"/> (a parallel branch that is no longer needed, or a cancelled
/// workflow), cancel its inbox task too, so officers never see work that no longer matters.
/// </summary>
internal sealed class CancelledTaskCleanup(IServiceScopeFactory scopes, TimeProvider clock, ILogger<CancelledTaskCleanup> logger)
    : INotificationHandler<ActivityCancelled>
{
    public async Task HandleAsync(ActivityCancelled notification, CancellationToken cancellationToken)
    {
        var context = notification.ActivityExecutionContext;
        if (context.Activity is not HumanTask
            || !context.Properties.TryGetValue(HumanTask.TaskIdProperty, out var raw)
            || !Guid.TryParse(raw?.ToString(), out var taskId))
        {
            return;
        }

        await using var scope = scopes.CreateAsyncScope();
        var tasks = scope.ServiceProvider.GetRequiredService<IHumanTaskRepository>();
        if (await tasks.GetAsync(taskId, cancellationToken) is not { Status: HumanTaskStatus.Open or HumanTaskStatus.Claimed } task)
        {
            return;
        }

        task.Cancel(clock.GetUtcNow());
        await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(cancellationToken);
        logger.LogInformation("Cancelled inbox task {TaskId}: its workflow branch was cancelled", taskId);
    }
}
