using Dsp.Applications.Application.Abstractions;
using Dsp.Applications.Domain.Applications;
using Dsp.Contracts.Applications;
using Dsp.Platform.Application.Abstractions;
using Dsp.Platform.Application.Messaging;
using ContractApplicant = Dsp.Contracts.Applications.Applicant;

namespace Dsp.Applications.Application.Applications;

/// <summary>Translates domain events into integration events, staged in the outbox in the same transaction.</summary>
internal sealed class ApplicationEventPublisher(IApplicationRepository repository, IEventBus bus) :
    IDomainEventHandler<ApplicationSubmittedDomainEvent>,
    IDomainEventHandler<ApplicationResubmittedDomainEvent>,
    IDomainEventHandler<ApplicationCancelledDomainEvent>,
    IDomainEventHandler<ApplicationStatusChangedDomainEvent>
{
    public async Task Handle(ApplicationSubmittedDomainEvent e, CancellationToken ct)
    {
        var a = await Load(e.ApplicationId, ct);
        await bus.PublishAsync(new ApplicationSubmitted(
            a.Id, a.ReferenceNumber, a.Service.ServiceId, a.Service.Version, a.Service.Code, a.Service.Name.Values,
            a.Service.Fee, a.Service.Currency, a.Service.WorkflowDefinitionId, Map(a.Applicant), a.SubmittedAt)
        {
            OnBehalfOf = a.OnBehalfOf is { } o ? new OrganizationRef(o.OrganizationId, o.Version, o.Name.Values) : null,
            RegistryItemId = a.SubjectItem?.ItemId,
            Data = a.Data,
        }, ct);
    }

    public async Task Handle(ApplicationResubmittedDomainEvent e, CancellationToken ct)
    {
        var a = await Load(e.ApplicationId, ct);
        await bus.PublishAsync(new ApplicationResubmitted(a.Id, a.ReferenceNumber, e.OccurredAt) { Data = a.Data }, ct);
    }

    public async Task Handle(ApplicationCancelledDomainEvent e, CancellationToken ct)
    {
        var a = await Load(e.ApplicationId, ct);
        await bus.PublishAsync(new ApplicationCancelled(a.Id, a.ReferenceNumber, e.OccurredAt), ct);
    }

    public async Task Handle(ApplicationStatusChangedDomainEvent e, CancellationToken ct)
    {
        var a = await Load(e.ApplicationId, ct);
        await bus.PublishAsync(new ApplicationStatusChanged(
            a.Id, a.ReferenceNumber, a.Service.Name.Values, Map(a.Applicant),
            e.Previous.ToString(), e.Current.ToString(), e.Note, e.OccurredAt,
            e.Reasons is { Count: > 0 } reasons ? [.. reasons.Select(r => new Dsp.Contracts.Workflow.DecisionReason(r.Code, r.Label.Values))] : null,
            e.Label is { } label ? new Dsp.Contracts.Workflow.ApplicationStatusLabel(label.Code, label.Internal.Values, label.External.Values) : null), ct);
    }

    private async Task<ServiceApplication> Load(Guid id, CancellationToken ct) =>
        await repository.GetAsync(id, ct) ?? throw new InvalidOperationException($"Application {id} is not tracked.");

    private static ContractApplicant Map(Domain.Applications.Applicant a) => new(a.UserId, a.Name.Values, a.EmiratesId, a.Email);
}
