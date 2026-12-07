using Dsp.Platform.Infrastructure.Messaging;
using Dsp.Platform.Infrastructure.Persistence;
using Dsp.Reference.Application.Lists;
using Dsp.Reference.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Dsp.Reference.Infrastructure;

public static class DependencyInjection
{
    public const string DatabaseResource = "reference-db";

    public static IHostApplicationBuilder AddReferenceInfrastructure(this IHostApplicationBuilder builder)
    {
        builder.AddDspSqlServer<ReferenceDbContext>(DatabaseResource);
        builder.AddDspMessaging<ReferenceDbContext>("reference");
        builder.Services.AddScoped<IReferenceListRepository, ReferenceListRepository>();
        return builder;
    }
}
