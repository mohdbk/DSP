using Dsp.Platform.Infrastructure.Security;
using Dsp.Content.Application.Abstractions;
using Dsp.Content.Infrastructure.Persistence;
using Dsp.Content.Infrastructure.Storage;
using Dsp.Platform.Infrastructure.Messaging;
using Dsp.Platform.Infrastructure.Persistence;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Dsp.Content.Infrastructure;

public static class DependencyInjection
{
    public const string DatabaseResource = "content-db";
    public const string StorageResource = "storage";

    public static IHostApplicationBuilder AddContentInfrastructure(this IHostApplicationBuilder builder)
    {
        builder.AddDspSqlServer<ContentDbContext>(DatabaseResource);
        builder.AddDspMessaging<ContentDbContext>("content");
        builder.AddDspMalwareScanning(); // media uploads are scanned too (ClamAV, Dsp:ClamAv)
        builder.Services.AddScoped<IMediaRepository, MediaRepository>();
        builder.Services.AddScoped<IHeroSlideRepository, HeroSlideRepository>();
        builder.Services.AddScoped<Dsp.Content.Application.Feedback.IFeedbackRepository, FeedbackRepository>();

        var storage = builder.Configuration.GetConnectionString(StorageResource)
            ?? throw new InvalidOperationException($"Connection string '{StorageResource}' is not configured.");
        builder.Services.AddSingleton(builder.Configuration.GetSection("Content").Get<ContentOptions>() ?? new ContentOptions());
        builder.Services.AddSingleton(_ => S3MediaStorage.CreateClient(storage));
        builder.Services.AddSingleton<IMediaStorage, S3MediaStorage>();
        return builder;
    }
}
