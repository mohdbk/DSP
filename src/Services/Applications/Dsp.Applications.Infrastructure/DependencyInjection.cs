using Dsp.Platform.Infrastructure.Validation;
using Dsp.Applications.Application.Abstractions;
using Dsp.Applications.Infrastructure.Catalog;
using Dsp.Applications.Infrastructure.Persistence;
using Dsp.Applications.Infrastructure.Registry;
using Dsp.Platform.Infrastructure.Http;
using Dsp.Applications.Infrastructure.Validation;
using Dsp.Platform.Infrastructure.Messaging;
using Dsp.Platform.Infrastructure.Persistence;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Dsp.Applications.Infrastructure;

public static class DependencyInjection
{
    public const string DatabaseResource = "applications-db";

    public static IHostApplicationBuilder AddApplicationsInfrastructure(this IHostApplicationBuilder builder)
    {
        builder.AddDspSqlServer<ApplicationsDbContext>(DatabaseResource);
        builder.AddDspMessaging<ApplicationsDbContext>("applications", typeof(DependencyInjection).Assembly);

        builder.Services.AddScoped<IApplicationRepository, ApplicationRepository>();
        builder.Services.AddScoped<IApplicationDraftRepository, ApplicationDraftRepository>();
        builder.Services.AddScoped<IReferenceNumberGenerator, SqlReferenceNumberGenerator>();
        builder.Services.AddTransient<IFormDataValidator, JsonSchemaFormDataValidator>();
        builder.AddReferenceLists();
        builder.Services.AddHttpClient<ICatalogClient, CatalogHttpClient>(client =>
            client.BaseAddress = new Uri(builder.Configuration["Services:Catalog"] ?? "https+http://catalog"));
        builder.Services.AddHttpClient<IRegistryClient, RegistryHttpClient>(client =>
                client.BaseAddress = new Uri(builder.Configuration["Services:Registry"] ?? "https+http://registry"))
            .ForwardUserCredentials();
        builder.AddOrganizationAccess();
        return builder;
    }
}
