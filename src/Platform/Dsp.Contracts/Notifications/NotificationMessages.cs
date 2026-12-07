namespace Dsp.Contracts.Notifications;

/// <summary>
/// Sends a notification to a citizen (in-app, plus email/SMS per the type's channel settings when contact details are known).
/// Title/body: language code → text. <c>Type</c>: a notification type code (unknown/inactive → "General").
/// </summary>
public sealed record SendNotification(
    Guid NotificationId,
    string RecipientUserId,
    string? RecipientEmail,
    string? RecipientMobile,
    IReadOnlyDictionary<string, string> Title,
    IReadOnlyDictionary<string, string> Body,
    Guid? ApplicationId,
    string? ReferenceNumber,
    string? Type = null);

/// <summary>Notification types (database-managed) were added, edited, activated or deactivated.</summary>
public sealed record NotificationTypesChanged(DateTimeOffset ChangedAt);
