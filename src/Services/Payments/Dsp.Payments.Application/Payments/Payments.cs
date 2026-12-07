using Dsp.Contracts.Access;
using Dsp.Contracts.Payments;
using Dsp.Payments.Domain.Payments;
using Dsp.Platform.Application.Abstractions;
using Dsp.Platform.Application.Messaging;
using Dsp.Platform.Domain;

namespace Dsp.Payments.Application.Payments;

public interface IPaymentRepository
{
    Task<Payment?> GetAsync(Guid id, CancellationToken cancellationToken);
    Task<Payment?> GetByApplicationAsync(Guid applicationId, CancellationToken cancellationToken);
    void Add(Payment payment);
}

/// <summary>Port to the payment provider (e.g. the government payment gateway). The local implementation is a mock.</summary>
public interface IPaymentGateway
{
    Task<PaymentGatewayResult> ChargeAsync(Payment payment, CancellationToken cancellationToken);
}

public sealed record PaymentGatewayResult(bool Succeeded, string? TransactionReference, string? FailureReason);

public sealed record PaymentDto(Guid Id, Guid ApplicationId, string ApplicationReference, decimal Amount, string Currency, PaymentState Status, string? TransactionReference, DateTimeOffset? PaidAt);

internal static class PaymentMapping
{
    public static PaymentDto ToDto(this Payment p) =>
        new(p.Id, p.ApplicationId, p.ApplicationReference, p.Amount, p.Currency, p.Status, p.TransactionReference, p.PaidAt);
}

// ---- Commands ----

/// <summary>Reaction to the workflow's RequestApplicationPayment command. Idempotent per application.</summary>
public sealed record RequestPaymentCommand(
    Guid ApplicationId, string ApplicationReference, string PayerId, decimal Amount, string Currency, Guid? OrganizationId = null, string? ServiceCode = null)
    : ICommand<Unit>;

internal sealed class RequestPaymentHandler(IPaymentRepository repository, IUnitOfWork unitOfWork, TimeProvider clock)
    : ICommandHandler<RequestPaymentCommand, Unit>
{
    public async Task<Result<Unit>> Handle(RequestPaymentCommand command, CancellationToken cancellationToken)
    {
        if (command.Amount <= 0 || await repository.GetByApplicationAsync(command.ApplicationId, cancellationToken) is not null)
        {
            return Unit.Value;
        }

        var payment = Payment.Request(command.ApplicationId, command.ApplicationReference, command.PayerId, command.Amount, command.Currency, clock.GetUtcNow(),
            command.OrganizationId, command.ServiceCode);
        if (payment.IsFailure)
        {
            return payment.Error;
        }

        repository.Add(payment.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Unit.Value;
    }
}

public sealed record PayCommand(Guid PaymentId) : ICommand<PaymentDto>;

internal sealed class PayHandler(IPaymentRepository repository, IPaymentGateway gateway, ICurrentUser user, IOrganizationAccess organizations, IUnitOfWork unitOfWork, TimeProvider clock)
    : ICommandHandler<PayCommand, PaymentDto>
{
    public async Task<Result<PaymentDto>> Handle(PayCommand command, CancellationToken cancellationToken)
    {
        var payment = await repository.GetAsync(command.PaymentId, cancellationToken);
        var allowed = payment switch
        {
            null => false,
            { OrganizationId: { } org } => await organizations.CanActAsync(org, payment.ServiceCode, cancellationToken),
            _ => payment.PayerId == user.UserId,
        };
        if (!allowed)
        {
            return PaymentErrors.NotFound($"id '{command.PaymentId}'");
        }

        if (!payment.IsPayable)
        {
            return PaymentErrors.AlreadyPaid;
        }

        var charge = await gateway.ChargeAsync(payment, cancellationToken);
        if (charge.Succeeded)
        {
            payment.MarkPaid(charge.TransactionReference!, clock.GetUtcNow());
        }
        else
        {
            payment.MarkFailed(charge.FailureReason ?? "Declined");
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return charge.Succeeded
            ? payment.ToDto()
            : Error.Validation("Payments.Declined", charge.FailureReason ?? "The payment was declined.");
    }
}

// ---- Queries ----

public sealed record GetPaymentByApplicationQuery(Guid ApplicationId) : IQuery<PaymentDto>;

internal sealed class GetPaymentByApplicationHandler(IPaymentRepository repository, ICurrentUser user, IAccessResolver access, IOrganizationAccess organizations)
    : IQueryHandler<GetPaymentByApplicationQuery, PaymentDto>
{
    public async Task<Result<PaymentDto>> Handle(GetPaymentByApplicationQuery query, CancellationToken cancellationToken)
    {
        var payment = await repository.GetByApplicationAsync(query.ApplicationId, cancellationToken);
        var allowed = payment is not null && (user.Kind == UserKind.Citizen
            ? payment.OrganizationId is { } org
                ? (await organizations.RepresentedAsync(cancellationToken)).Contains(org)
                : payment.PayerId == user.UserId
            : (await access.GetCurrentAsync(cancellationToken)).Has(Permissions.Payments.View));
        return allowed ? payment!.ToDto() : PaymentErrors.NotFound($"application '{query.ApplicationId}'");
    }
}

// ---- Domain events → integration events ----

internal sealed class PublishPaymentRequested(IPaymentRepository repository, IEventBus bus) : IDomainEventHandler<PaymentRequestedDomainEvent>
{
    public async Task Handle(PaymentRequestedDomainEvent e, CancellationToken cancellationToken)
    {
        var p = (await repository.GetAsync(e.PaymentId, cancellationToken))!;
        await bus.PublishAsync(new PaymentRequested(p.Id, p.ApplicationId, p.Amount, p.Currency, p.CreatedAt), cancellationToken);
    }
}

internal sealed class PublishPaymentCompleted(IPaymentRepository repository, IEventBus bus) : IDomainEventHandler<PaymentCompletedDomainEvent>
{
    public async Task Handle(PaymentCompletedDomainEvent e, CancellationToken cancellationToken)
    {
        var p = (await repository.GetAsync(e.PaymentId, cancellationToken))!;
        await bus.PublishAsync(new PaymentCompleted(p.Id, p.ApplicationId, p.PayerId, p.Amount, p.Currency, p.TransactionReference!, p.PaidAt!.Value), cancellationToken);
    }
}
