using Dsp.Platform.Application;
using Microsoft.Extensions.DependencyInjection;

namespace Dsp.Payments.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddPaymentsApplication(this IServiceCollection services) =>
        services.AddApplicationHandlers(typeof(DependencyInjection).Assembly);
}
