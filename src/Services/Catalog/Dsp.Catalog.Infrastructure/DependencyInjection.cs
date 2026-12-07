using Dsp.Catalog.Application.Abstractions;
using Dsp.Catalog.Infrastructure.Persistence;
using Dsp.Catalog.Infrastructure.Schema;
using Dsp.Platform.Infrastructure.Messaging;
using Dsp.Platform.Infrastructure.Persistence;
using Dsp.Platform.Infrastructure.Http;
using Dsp.Platform.Infrastructure.Validation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Dsp.Catalog.Infrastructure;

public static class DependencyInjection
{
    public const string DatabaseResource = "catalog-db";

    public static IHostApplicationBuilder AddCatalogInfrastructure(this IHostApplicationBuilder builder)
    {
        builder.AddDspSqlServer<CatalogDbContext>(DatabaseResource);
        builder.AddDspMessaging<CatalogDbContext>("catalog", typeof(DependencyInjection).Assembly);
        builder.AddReferenceLists(); // applicant types and channels are codes of reference lists
        builder.AddCurrencies(); // fee currencies must be enabled
        builder.Services.AddScoped<IServiceRepository, ServiceRepository>();
        builder.Services.AddScoped<ITopicRepository, TopicRepository>();
        builder.Services.AddScoped<ISearchSynonymRepository, SearchSynonymRepository>();
        builder.Services.AddScoped<IKnownProcessRepository, KnownProcessRepository>();
        builder.Services.AddSingleton<IJsonSchemaChecker, NJsonSchemaChecker>();
        return builder;
    }
}
