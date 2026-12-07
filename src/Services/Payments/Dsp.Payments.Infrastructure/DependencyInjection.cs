using Dsp.Platform.Infrastructure.Http;
using Dsp.Payments.Application.Payments;
using Dsp.Payments.Infrastructure.Gateway;
using Dsp.Payments.Infrastructure.Persistence;
using Dsp.Platform.Infrastructure.Messaging;
using Dsp.Platform.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Dsp.Payments.Infrastructure;

public static class DependencyInjection
{
    public const string DatabaseResource = "payments-db";

    public static IHostApplicationBuilder AddPaymentsInfrastructure(this IHostApplicationBuilder builder)
    {
        builder.AddDspSqlServer<PaymentsDbContext>(DatabaseResource);
        builder.AddDspMessaging<PaymentsDbContext>("payments", typeof(DependencyInjection).Assembly);
        builder.Services.AddScoped<IPaymentRepository, PaymentRepository>();
        builder.AddOrganizationAccess();
        builder.Services.AddScoped<IPaymentGateway, MockPaymentGateway>();
        return builder;
    }
}
