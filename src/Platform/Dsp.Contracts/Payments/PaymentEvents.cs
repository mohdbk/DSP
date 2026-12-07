namespace Dsp.Contracts.Payments;

/// <summary>A payment request was created for an application's fee.</summary>
public sealed record PaymentRequested(
    Guid PaymentId,
    Guid ApplicationId,
    decimal Amount,
    string Currency,
    DateTimeOffset RequestedAt);

/// <summary>The fee was paid successfully.</summary>
public sealed record PaymentCompleted(
    Guid PaymentId,
    Guid ApplicationId,
    string PayerId,
    decimal Amount,
    string Currency,
    string TransactionReference,
    DateTimeOffset PaidAt);
