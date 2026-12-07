using Dsp.Payments.Application.Payments;
using Dsp.Platform.Application.Messaging;
using Dsp.Platform.Web.Auth;
using Dsp.Platform.Web.Endpoints;

namespace Dsp.Payments.Api.Endpoints;

internal sealed class PaymentEndpoints : IEndpointModule
{
    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/payments").WithTags("Payments");

        group.MapGet("/by-application/{applicationId:guid}", async (Guid applicationId, IQueryHandler<GetPaymentByApplicationQuery, PaymentDto> handler, CancellationToken ct) =>
                (await handler.Handle(new GetPaymentByApplicationQuery(applicationId), ct)).ToHttp())
            .RequireAuthorization(DspPolicies.Authenticated);

        group.MapPost("/{paymentId:guid}/pay", async (Guid paymentId, ICommandHandler<PayCommand, PaymentDto> handler, CancellationToken ct) =>
                (await handler.Handle(new PayCommand(paymentId), ct)).ToHttp())
            .RequireAuthorization(DspPolicies.Citizen);
    }
}
