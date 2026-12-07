using Dsp.Platform.Application.Lists;
using System.Security.Cryptography;
using System.Text;
using Dsp.Notifications.Domain.Notifications;
using Dsp.Platform.Application.Abstractions;
using Dsp.Platform.Application.Messaging;
using Dsp.Platform.Domain;
using Dsp.Platform.Domain.Localization;
using Microsoft.Extensions.Logging;

namespace Dsp.Notifications.Application.Notifications;

public interface INotificationRepository
{
    Task<Notification?> GetAsync(Guid id, CancellationToken cancellationToken);
    Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken);
    IQueryable<Notification> QueryForUser(string userId);
    Task MarkAllReadAsync(string userId, DateTimeOffset now, CancellationToken cancellationToken);
    void Add(Notification notification);
}

public interface IEmailSender
{
    Task SendAsync(string to, string subject, string htmlBody, CancellationToken cancellationToken);
}

public interface ISmsSender
{
    Task SendAsync(string mobile, string text, CancellationToken cancellationToken);
}

public sealed record NotificationDto(Guid Id, string Type, LocalizedText Title, LocalizedText Body, Guid? ApplicationId, string? ReferenceNumber, DateTimeOffset CreatedAt, DateTimeOffset? ReadAt);


// ---------- Delivering ----------

/// <param name="SourceKey">Stable key of the triggering message (e.g. "status:{appId}:{status}:{at}") → deterministic id for idempotency.</param>
public sealed record DeliverNotificationCommand(
    string SourceKey, string RecipientUserId, string? Email, string? Mobile, LocalizedMessage Message, Guid? ApplicationId, string? ReferenceNumber,
    string? Type = null)
    : ICommand<Unit>;

internal sealed class DeliverNotificationHandler(
    INotificationRepository repository, NotificationTypeResolver typeResolver, IEmailSender email, ISmsSender sms, IUnitOfWork unitOfWork,
    TimeProvider clock, LanguageSettings languages, ILogger<DeliverNotificationHandler> logger) : ICommandHandler<DeliverNotificationCommand, Unit>
{
    public async Task<Result<Unit>> Handle(DeliverNotificationCommand c, CancellationToken cancellationToken)
    {
        var id = DeterministicId(c.SourceKey);
        if (await repository.ExistsAsync(id, cancellationToken))
        {
            return Unit.Value;
        }

        var now = clock.GetUtcNow();
        var type = await typeResolver.ResolveAsync(c.Type, cancellationToken);
        var (sendEmail, sendSms) = DeliveryChannels.For(type, c.Email, c.Mobile);
        var notification = Notification.Create(id, type.Code, c.RecipientUserId, c.Email, c.Mobile, c.Message, c.ApplicationId, c.ReferenceNumber, now);
        repository.Add(notification);

        // In-app delivery is the source of truth; email/SMS are best effort and must not block it.
        if (sendEmail)
        {
            try
            {
                var subject = string.Join(" | ", languages.Supported.Select(l => c.Message.Title.Get(l.Code, languages.Fallbacks)).Distinct());
                await email.SendAsync(c.Email!, subject, EmailTemplate.Render(c.Message, languages), cancellationToken);
                notification.MarkEmailSent(now);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Email delivery failed for notification {NotificationId}", id);
            }
        }

        if (sendSms)
        {
            try
            {
                await sms.SendAsync(c.Mobile!, string.Join("\n", languages.Supported.Select(l => c.Message.Body.Get(l.Code, languages.Fallbacks)).Distinct()), cancellationToken);
                notification.MarkSmsSent(now);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "SMS delivery failed for notification {NotificationId}", id);
            }
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Unit.Value;
    }

    private static Guid DeterministicId(string key) => new(SHA256.HashData(Encoding.UTF8.GetBytes(key)).AsSpan(0, 16));
}

internal static class EmailTemplate
{
    /// <summary>One section per enabled language, in configured order, each with its own lang/dir.</summary>
    public static string Render(LocalizedMessage m, LanguageSettings languages)
    {
        var sections = languages.Supported.Select(l =>
        {
            var dir = l.Direction == TextDirection.Rtl ? "rtl" : "ltr";
            var align = l.Direction == TextDirection.Rtl ? "right" : "left";
            return $"""
                <div dir="{dir}" lang="{l.Code}" style="text-align:{align};padding:16px 0;border-bottom:1px solid #e5e0d5">
                  <h2 style="color:#92722A">{Encode(m.Title.Get(l.Code, languages.Fallbacks))}</h2><p>{Encode(m.Body.Get(l.Code, languages.Fallbacks))}</p>
                </div>
                """;
        });
        return $"""<div style="font-family:Inter,Arial,sans-serif;max-width:600px;margin:auto">{string.Concat(sections)}</div>""";
    }

    private static string Encode(string value) => System.Net.WebUtility.HtmlEncode(value);
}

// ---------- Reading ----------

public sealed record GetMyNotificationsQuery(ListRequest List) : IQuery<ListPage<NotificationDto>>;

internal sealed class GetMyNotificationsHandler(INotificationRepository repository, ICurrentUser user, IListExecutor lists) : IQueryHandler<GetMyNotificationsQuery, ListPage<NotificationDto>>
{
    public async Task<Result<ListPage<NotificationDto>>> Handle(GetMyNotificationsQuery query, CancellationToken cancellationToken) =>
        await lists.ExecuteAsync(repository.QueryForUser(user.UserId), NotificationLists.Mine, query.List,
            n => new NotificationDto(n.Id, n.Type, n.Title, n.Body, n.ApplicationId, n.ReferenceNumber, n.CreatedAt, n.ReadAt), cancellationToken);
}

public sealed record MarkReadCommand(Guid? Id) : ICommand<Unit>;

internal sealed class MarkReadHandler(INotificationRepository repository, ICurrentUser user, IUnitOfWork unitOfWork, TimeProvider clock)
    : ICommandHandler<MarkReadCommand, Unit>
{
    public async Task<Result<Unit>> Handle(MarkReadCommand command, CancellationToken cancellationToken)
    {
        if (command.Id is null)
        {
            await repository.MarkAllReadAsync(user.UserId, clock.GetUtcNow(), cancellationToken);
            return Unit.Value;
        }

        var notification = await repository.GetAsync(command.Id.Value, cancellationToken);
        if (notification is null || notification.RecipientUserId != user.UserId)
        {
            return Error.NotFound("Notifications.NotFound", "Notification not found.");
        }

        notification.MarkRead(clock.GetUtcNow());
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Unit.Value;
    }
}
