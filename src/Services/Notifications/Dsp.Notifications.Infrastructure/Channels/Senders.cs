using System.Data.Common;
using Dsp.Notifications.Application.Notifications;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Logging;
using MimeKit;

namespace Dsp.Notifications.Infrastructure.Channels;

public sealed class EmailOptions
{
    public string FromAddress { get; set; } = "no-reply@dsp.local";
    public string FromName { get; set; } = "Digital Services Platform | منصة الخدمات الرقمية";
}

/// <summary>SMTP via MailKit. Connection string "Endpoint=smtp://host:port[;Username=..;Password=..]" (Mailpit locally).</summary>
internal sealed class SmtpEmailSender(string connectionString, EmailOptions options) : IEmailSender
{
    public async Task SendAsync(string to, string subject, string htmlBody, CancellationToken cancellationToken)
    {
        var parts = new DbConnectionStringBuilder { ConnectionString = connectionString };
        var endpoint = new Uri((string)parts["Endpoint"]);

        var message = new MimeMessage();
        message.From.Add(new MailboxAddress(options.FromName, options.FromAddress));
        message.To.Add(MailboxAddress.Parse(to));
        message.Subject = subject;
        message.Body = new BodyBuilder { HtmlBody = htmlBody }.ToMessageBody();

        using var client = new SmtpClient();
        await client.ConnectAsync(endpoint.Host, endpoint.Port, SecureSocketOptions.Auto, cancellationToken);
        if (parts.TryGetValue("Username", out var user) && parts.TryGetValue("Password", out var password))
        {
            await client.AuthenticateAsync((string)user, (string)password, cancellationToken);
        }

        await client.SendAsync(message, cancellationToken);
        await client.DisconnectAsync(true, cancellationToken);
    }
}

/// <summary>Placeholder for the SMS gateway (e.g. the TDRA-approved provider). Logs instead of sending.</summary>
internal sealed class LoggingSmsSender(ILogger<LoggingSmsSender> logger) : ISmsSender
{
    public Task SendAsync(string mobile, string text, CancellationToken cancellationToken)
    {
        logger.LogInformation("SMS to {Mobile} (not sent: no SMS gateway configured)", mobile[..Math.Min(5, mobile.Length)] + "***");
        return Task.CompletedTask;
    }
}
