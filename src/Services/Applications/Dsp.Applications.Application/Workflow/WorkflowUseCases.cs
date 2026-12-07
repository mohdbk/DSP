using Dsp.Applications.Application.Abstractions;
using Dsp.Applications.Domain.Applications;
using Dsp.Platform.Application.Abstractions;
using Dsp.Platform.Application.Messaging;
using Dsp.Platform.Domain;

namespace Dsp.Applications.Application.Workflow;

// Reactions to messages from the Workflow and Payments services. All are idempotent.

public sealed record SetStatusCommand(Guid ApplicationId, string Status, string? Note, string ActorId,
    IReadOnlyList<StatusReason>? Reasons = null, IReadOnlyList<string>? CorrectionFields = null, StatusLabel? Label = null) : ICommand<Unit>;

internal sealed class SetStatusHandler(IApplicationRepository repository, IUnitOfWork unitOfWork, TimeProvider clock) : ICommandHandler<SetStatusCommand, Unit>
{
    public async Task<Result<Unit>> Handle(SetStatusCommand command, CancellationToken cancellationToken)
    {
        if (!Enum.TryParse<ApplicationStatus>(command.Status, ignoreCase: true, out var status))
        {
            return Error.Invalid("Applications.UnknownStatus", "status", Message.Of("application.status", "Choose one of the listed statuses."));
        }

        var application = await repository.GetAsync(command.ApplicationId, cancellationToken);
        if (application is null)
        {
            return ApplicationErrors.NotFound(command.ApplicationId);
        }

        var result = application.SetStatus(status, command.Note, command.ActorId, clock.GetUtcNow(), command.Reasons, command.CorrectionFields, command.Label);
        if (result.IsFailure)
        {
            return result.Error;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Unit.Value;
    }
}

public sealed record AttachWorkflowCommand(Guid ApplicationId, string WorkflowInstanceId) : ICommand<Unit>;

internal sealed class AttachWorkflowHandler(IApplicationRepository repository, IUnitOfWork unitOfWork, TimeProvider clock) : ICommandHandler<AttachWorkflowCommand, Unit>
{
    public async Task<Result<Unit>> Handle(AttachWorkflowCommand command, CancellationToken cancellationToken)
    {
        var application = await repository.GetAsync(command.ApplicationId, cancellationToken);
        if (application is null)
        {
            return ApplicationErrors.NotFound(command.ApplicationId);
        }

        application.AttachWorkflow(command.WorkflowInstanceId, clock.GetUtcNow());
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Unit.Value;
    }
}

public sealed record AttachPaymentCommand(Guid ApplicationId, Guid PaymentId, decimal Amount) : ICommand<Unit>;

internal sealed class AttachPaymentHandler(IApplicationRepository repository, IUnitOfWork unitOfWork, TimeProvider clock) : ICommandHandler<AttachPaymentCommand, Unit>
{
    public async Task<Result<Unit>> Handle(AttachPaymentCommand command, CancellationToken cancellationToken)
    {
        var application = await repository.GetAsync(command.ApplicationId, cancellationToken);
        if (application is null)
        {
            return ApplicationErrors.NotFound(command.ApplicationId);
        }

        application.AttachPayment(command.PaymentId, command.Amount, clock.GetUtcNow());
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Unit.Value;
    }
}

public sealed record ConfirmPaymentCommand(Guid ApplicationId, Guid PaymentId, DateTimeOffset PaidAt) : ICommand<Unit>;

internal sealed class ConfirmPaymentHandler(IApplicationRepository repository, IUnitOfWork unitOfWork) : ICommandHandler<ConfirmPaymentCommand, Unit>
{
    public async Task<Result<Unit>> Handle(ConfirmPaymentCommand command, CancellationToken cancellationToken)
    {
        var application = await repository.GetAsync(command.ApplicationId, cancellationToken);
        if (application is null)
        {
            return ApplicationErrors.NotFound(command.ApplicationId);
        }

        application.ConfirmPayment(command.PaymentId, command.PaidAt);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Unit.Value;
    }
}
