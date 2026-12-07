using Dsp.Contracts.Workflow;
using Dsp.Platform.Application.Abstractions;
using Dsp.Platform.Application.Messaging;
using Dsp.Workflow.Application.Abstractions;
using Dsp.Workflow.Domain.Tasks;

namespace Dsp.Workflow.Application.Tasks;

internal sealed class PublishHumanTaskCreated(IHumanTaskRepository repository, IEventBus bus) : IDomainEventHandler<HumanTaskCreatedDomainEvent>
{
    public async Task Handle(HumanTaskCreatedDomainEvent e, CancellationToken cancellationToken)
    {
        var t = await repository.GetAsync(e.TaskId, cancellationToken)
            ?? throw new InvalidOperationException($"Task {e.TaskId} is not tracked.");
        await bus.PublishAsync(new HumanTaskCreated(t.Id, t.ApplicationId, t.ReferenceNumber, t.Queue, t.Title.Values, t.CreatedAt), cancellationToken);
    }
}

/// <summary>Also the trigger that resumes the waiting workflow (see the HumanTaskCompleted consumer).</summary>
internal sealed class PublishHumanTaskCompleted(IHumanTaskRepository repository, IEventBus bus) : IDomainEventHandler<HumanTaskCompletedDomainEvent>
{
    public async Task Handle(HumanTaskCompletedDomainEvent e, CancellationToken cancellationToken)
    {
        var t = await repository.GetAsync(e.TaskId, cancellationToken)
            ?? throw new InvalidOperationException($"Task {e.TaskId} is not tracked.");
        await bus.PublishAsync(new HumanTaskCompleted(t.Id, t.ApplicationId, t.Outcome!, t.Note, t.CompletedBy!, t.CompletedAt!.Value), cancellationToken);
    }
}
