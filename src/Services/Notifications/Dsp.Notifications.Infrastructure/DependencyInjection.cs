using Dsp.Notifications.Application.Notifications;
using Dsp.Notifications.Infrastructure.Channels;
using Dsp.Notifications.Infrastructure.Persistence;
using Dsp.Platform.Infrastructure.Messaging;
using Dsp.Platform.Infrastructure.Persistence;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Dsp.Notifications.Infrastructure;

public static class DependencyInjection
{
    public const string DatabaseResource = "notifications-db";
    public const string SmtpResource = "smtp";

    public static IHostApplicationBuilder AddNotificationsInfrastructure(this IHostApplicationBuilder builder)
    {
        builder.AddDspSqlServer<NotificationsDbContext>(DatabaseResource);
        builder.AddDspMessaging<NotificationsDbContext>("notifications", typeof(DependencyInjection).Assembly);
        builder.Services.AddScoped<INotificationRepository, NotificationRepository>();
        builder.Services.AddScoped<INotificationTypeRepository, NotificationTypeRepository>();

        var smtp = builder.Configuration.GetConnectionString(SmtpResource)
            ?? throw new InvalidOperationException($"Connection string '{SmtpResource}' is not configured.");
        var emailOptions = builder.Configuration.GetSection("Email").Get<EmailOptions>() ?? new EmailOptions();
        builder.Services.AddSingleton<IEmailSender>(new SmtpEmailSender(smtp, emailOptions));
        builder.Services.AddSingleton<ISmsSender, LoggingSmsSender>();
        builder.Services.AddMemoryCache();
        builder.Services.AddHttpClient<INotificationTemplateSource, LocalizationTemplateSource>(c => c.BaseAddress = new Uri("https+http://localization"));
        return builder;
    }
}
