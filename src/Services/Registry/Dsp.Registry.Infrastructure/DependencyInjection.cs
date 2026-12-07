using Dsp.Platform.Infrastructure.Validation;
using Dsp.Registry.Infrastructure.Catalog;
using Dsp.Registry.Infrastructure.Validation;
using Dsp.Platform.Infrastructure.Messaging;
using Dsp.Platform.Infrastructure.Persistence;
using Dsp.Registry.Application.Abstractions;
using Dsp.Registry.Infrastructure.Messaging;
using Dsp.Registry.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Dsp.Registry.Infrastructure;

public static class DependencyInjection
{
    public const string DatabaseResource = "registry-db";

    public static IHostApplicationBuilder AddRegistryInfrastructure(this IHostApplicationBuilder builder)
    {
        builder.AddDspSqlServer<RegistryDbContext>(DatabaseResource);
        builder.AddDspMessaging<RegistryDbContext>("registry", typeof(DependencyInjection).Assembly);
        builder.Services.AddScoped<IEntityRepository, EntityRepository>();
        builder.Services.AddScoped<IEntityTypeRepository, EntityTypeRepository>();
        builder.Services.AddTransient<IProfileValidator, JsonSchemaProfileValidator>();
        builder.AddReferenceLists();
        builder.Services.AddMemoryCache();
        builder.Services.AddScoped<ILookupConnectorRepository, LookupConnectorRepository>();
        builder.Services.AddScoped<IExternalLookup, Dsp.Registry.Infrastructure.Connectors.HttpExternalLookup>();
        builder.Services.AddHttpClient(Dsp.Registry.Infrastructure.Connectors.HttpExternalLookup.ClientName);
        builder.Services.AddHttpClient<IServiceCategories, CatalogServiceCategories>(client =>
            client.BaseAddress = new Uri(builder.Configuration["Services:Catalog"] ?? "https+http://catalog"));
        builder.Services.AddScoped<IRegistryItemRepository, RegistryItemRepository>();
        builder.Services.AddScoped<IRegistryItemTypeRepository, RegistryItemTypeRepository>();
        builder.Services.AddHostedService<ItemExpiryService>();
        return builder;
    }
}
