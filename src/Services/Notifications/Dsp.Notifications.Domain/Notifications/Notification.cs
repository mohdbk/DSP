using Dsp.Platform.Domain;
using Dsp.Platform.Domain.Localization;

namespace Dsp.Notifications.Domain.Notifications;

/// <summary>A message to a citizen in every enabled language: always stored for the in-app inbox, also delivered by email/SMS when possible.</summary>
public sealed class Notification : AggregateRoot<Guid>
{
    private Notification() { } // EF Core

    public string RecipientUserId { get; private set; } = null!;

    /// <summary>Code of the <see cref="NotificationType"/> (an application status, "General" or an admin-defined type).</summary>
    public string Type { get; private set; } = NotificationType.General;
    public string? RecipientEmail { get; private set; }
    public string? RecipientMobile { get; private set; }
    public LocalizedText Title { get; private set; } = LocalizedText.Empty;
    public LocalizedText Body { get; private set; } = LocalizedText.Empty;
    public Guid? ApplicationId { get; private set; }
    public string? ReferenceNumber { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? ReadAt { get; private set; }
    public DateTimeOffset? EmailSentAt { get; private set; }
    public DateTimeOffset? SmsSentAt { get; private set; }

    /// <param name="id">Deterministic id from the source message, so redelivery never creates duplicates.</param>
    public static Notification Create(Guid id, string type, string recipientUserId, string? email, string? mobile, LocalizedMessage message,
        Guid? applicationId, string? referenceNumber, DateTimeOffset now) => new()
    {
        Id = id,
        Type = string.IsNullOrWhiteSpace(type) ? NotificationType.General : type,
        RecipientUserId = recipientUserId,
        RecipientEmail = email,
        RecipientMobile = mobile,
        Title = message.Title,
        Body = message.Body,
        ApplicationId = applicationId,
        ReferenceNumber = referenceNumber,
        CreatedAt = now,
    };

    public void MarkRead(DateTimeOffset now) => ReadAt ??= now;

    public void MarkEmailSent(DateTimeOffset now) => EmailSentAt = now;

    public void MarkSmsSent(DateTimeOffset now) => SmsSentAt = now;
}

public sealed record LocalizedMessage(LocalizedText Title, LocalizedText Body);
