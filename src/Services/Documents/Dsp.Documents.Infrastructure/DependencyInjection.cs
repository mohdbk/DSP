using Dsp.Platform.Infrastructure.Security;
using Dsp.Platform.Infrastructure.Http;
using Dsp.Documents.Application.Documents;
using Dsp.Documents.Infrastructure.Persistence;
using Dsp.Documents.Infrastructure.Storage;
using Dsp.Platform.Infrastructure.Messaging;
using Dsp.Platform.Infrastructure.Persistence;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Dsp.Documents.Infrastructure;

public static class DependencyInjection
{
    public const string DatabaseResource = "documents-db";
    public const string StorageResource = "storage";

    public static IHostApplicationBuilder AddDocumentsInfrastructure(this IHostApplicationBuilder builder)
    {
        builder.AddDspSqlServer<DocumentsDbContext>(DatabaseResource);
        builder.AddDspMessaging<DocumentsDbContext>("documents", typeof(DependencyInjection).Assembly);
        builder.Services.AddScoped<IDocumentRepository, DocumentRepository>();
        builder.AddOrganizationAccess();

        var storageConnection = builder.Configuration.GetConnectionString(StorageResource)
            ?? throw new InvalidOperationException($"Connection string '{StorageResource}' is not configured.");
        builder.Services.AddSingleton(builder.Configuration.GetSection("Storage").Get<StorageOptions>() ?? new StorageOptions());
        builder.Services.AddSingleton(_ => S3FileStorage.CreateClient(storageConnection));
        builder.Services.AddSingleton<IFileStorage, S3FileStorage>();
        builder.AddDspMalwareScanning(); // ClamAV (Dsp:ClamAv); fails closed outside Development

        // Certificates: layouts and issued certificates in the database, PDFs rendered by Gotenberg.
        builder.Services.AddScoped<Dsp.Documents.Application.Certificates.ICertificateTemplateRepository, CertificateTemplateRepository>();
        builder.Services.AddScoped<Dsp.Documents.Application.Certificates.ICertificateRepository, CertificateRepository>();
        builder.Services.AddSingleton(builder.Configuration.GetSection("Certificates").Get<Dsp.Documents.Application.Certificates.CertificateOptions>()
            ?? new Dsp.Documents.Application.Certificates.CertificateOptions());
        builder.Services.AddSingleton<Dsp.Documents.Application.Certificates.IQrCodes, Certificates.QrCodes>();
        builder.Services.AddHttpClient<Dsp.Documents.Application.Certificates.IPdfRenderer, Certificates.GotenbergPdfRenderer>(client =>
        {
            client.BaseAddress = new Uri((builder.Configuration["Services:Gotenberg"] ?? "http://localhost:3000").TrimEnd('/') + "/");
            client.Timeout = TimeSpan.FromSeconds(60);
        });
        builder.Services.AddHostedService<Certificates.CertificateSeeder>();
        return builder;
    }
}
