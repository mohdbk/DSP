using Dsp.Platform.Domain;

namespace Dsp.Payments.Domain.Payments;

/// <summary>The fee owed for one application. Exactly one payment per application.</summary>
public sealed class Payment : AggregateRoot<Guid>
{
    private Payment() { } // EF Core

    public Guid ApplicationId { get; private set; }
    public string ApplicationReference { get; private set; } = null!;
    public string PayerId { get; private set; } = null!;

    /// <summary>Set when the application was made for an organisation: its representatives authorised for <see cref="ServiceCode"/> may pay.</summary>
    public Guid? OrganizationId { get; private set; }

    public string? ServiceCode { get; private set; }
    public decimal Amount { get; private set; }
    public string Currency { get; private set; } = null!;
    public PaymentState Status { get; private set; }
    public string? TransactionReference { get; private set; }
    public string? FailureReason { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? PaidAt { get; private set; }

    public static Result<Payment> Request(Guid applicationId, string applicationReference, string payerId, decimal amount, string currency, DateTimeOffset now,
        Guid? organizationId = null, string? serviceCode = null)
    {
        if (amount <= 0)
        {
            return Error.Validation("Payments.InvalidAmount", "A payment amount must be positive.");
        }

        var payment = new Payment
        {
            Id = Guid.CreateVersion7(),
            ApplicationId = applicationId,
            ApplicationReference = applicationReference,
            PayerId = payerId,
            OrganizationId = organizationId,
            ServiceCode = serviceCode,
            Amount = amount,
            Currency = currency,
            Status = PaymentState.Pending,
            CreatedAt = now,
        };
        payment.Raise(new PaymentRequestedDomainEvent(payment.Id, now));
        return payment;
    }

    public Result MarkPaid(string transactionReference, DateTimeOffset paidAt)
    {
        if (Status == PaymentState.Paid)
        {
            return PaymentErrors.AlreadyPaid;
        }

        Status = PaymentState.Paid;
        TransactionReference = transactionReference;
        FailureReason = null;
        PaidAt = paidAt;
        Raise(new PaymentCompletedDomainEvent(Id, paidAt));
        return Result.Success();
    }

    /// <summary>A declined attempt; the citizen may retry, so the payment stays payable.</summary>
    public void MarkFailed(string reason)
    {
        if (Status != PaymentState.Paid)
        {
            Status = PaymentState.Failed;
            FailureReason = reason;
        }
    }

    public bool IsPayable => Status is PaymentState.Pending or PaymentState.Failed;
}

public enum PaymentState
{
    Pending,
    Paid,
    Failed,
}

public sealed record PaymentRequestedDomainEvent(Guid PaymentId, DateTimeOffset OccurredAt) : DomainEvent(OccurredAt);

public sealed record PaymentCompletedDomainEvent(Guid PaymentId, DateTimeOffset OccurredAt) : DomainEvent(OccurredAt);

public static class PaymentErrors
{
    public static readonly Error AlreadyPaid = Error.Conflict("Payments.AlreadyPaid", "This payment has already been made.");

    public static Error NotFound(string what) => Error.NotFound("Payments.NotFound", $"Payment for {what} was not found.");
}
