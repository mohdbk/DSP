using Dsp.Payments.Application.Payments;
using Dsp.Payments.Domain.Payments;
using Microsoft.Extensions.Logging;

namespace Dsp.Payments.Infrastructure.Gateway;

/// <summary>
/// Development stand-in for the real payment provider. Always approves.
/// Replace with an adapter for the government payment gateway (redirect + callback/webhook flow).
/// </summary>
internal sealed class MockPaymentGateway(ILogger<MockPaymentGateway> logger) : IPaymentGateway
{
    public Task<PaymentGatewayResult> ChargeAsync(Payment payment, CancellationToken cancellationToken)
    {
        var reference = $"MOCK-{Guid.NewGuid():N}"[..20].ToUpperInvariant();
        logger.LogInformation("Mock gateway approved {Amount} {Currency} for application {Reference} → {Transaction}",
            payment.Amount, payment.Currency, payment.ApplicationReference, reference);
        return Task.FromResult(new PaymentGatewayResult(true, reference, null));
    }
}
