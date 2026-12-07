using System.Text.RegularExpressions;
using Dsp.Platform.Domain;
using Dsp.Platform.Domain.Localization;

namespace Dsp.Notifications.Domain.Notifications;

public enum NotificationTone
{
    Neutral,
    Info,
    Success,
    Warning,
    Danger,
}

/// <summary>
/// A database-managed kind of notification (icon, tone, channels). Application statuses are system types;
/// administrators can add their own (used by workflow "Send notification" activities).
/// </summary>
public sealed partial class NotificationType : AggregateRoot<string>
{
    public const string General = "General";

    /// <summary>Curated icon vocabulary (mapped to Phosphor icons by the frontends).</summary>
    public static readonly IReadOnlyList<string> Icons =
    [
        "bell", "paper-plane", "credit-card", "hourglass", "magnifying-glass", "pencil", "check-circle", "x-circle", "prohibit",
        "info", "warning", "calendar", "clock", "file-text", "chat", "megaphone", "shield-check", "user", "star", "gift",
    ];

    private NotificationType() { } // EF Core

    public string Code => Id;
    public LocalizedText Name { get; private set; } = LocalizedText.Empty;
    public LocalizedText? Description { get; private set; }
    public string Icon { get; private set; } = "bell";
    public NotificationTone Tone { get; private set; }
    public bool EmailEnabled { get; private set; }
    public bool SmsEnabled { get; private set; }
    public bool IsActive { get; private set; }
    public bool IsSystem { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public string CreatedBy { get; private set; } = null!;
    public DateTimeOffset UpdatedAt { get; private set; }
    public string UpdatedBy { get; private set; } = null!;

    public static Result<NotificationType> Create(
        string code, NotificationTypeData data, bool isSystem, IReadOnlyList<string> requiredLanguages, string actor, DateTimeOffset now)
    {
        code = code?.Trim() ?? string.Empty;
        if (!CodePattern().IsMatch(code))
        {
            return Invalid("code", "Code must start with a letter and contain 2-41 letters, digits or dashes.");
        }

        var type = new NotificationType { Id = code, IsSystem = isSystem, IsActive = true, CreatedAt = now, CreatedBy = actor };
        var updated = type.Update(data, requiredLanguages, actor, now);
        return updated.IsSuccess ? type : updated.Error;
    }

    public Result Update(NotificationTypeData data, IReadOnlyList<string> requiredLanguages, string actor, DateTimeOffset now)
    {
        var errors = new Dictionary<string, string[]>();
        foreach (var missing in data.Name.MissingLanguages(requiredLanguages))
        {
            errors[$"name/{missing}"] = [$"Translation required ({missing})."];
        }

        if (data.Description is { IsEmpty: false } description)
        {
            foreach (var missing in description.MissingLanguages(requiredLanguages))
            {
                errors[$"description/{missing}"] = [$"Translation required ({missing})."];
            }
        }

        if (!Icons.Contains(data.Icon))
        {
            errors["icon"] = [$"Unknown icon '{data.Icon}'."];
        }

        if (errors.Count > 0)
        {
            return Error.Validation("Notifications.InvalidType", "The notification type is invalid.", errors);
        }

        Name = data.Name;
        Description = data.Description is { IsEmpty: false } d ? d : null;
        Icon = data.Icon;
        Tone = data.Tone;
        EmailEnabled = data.EmailEnabled;
        SmsEnabled = data.SmsEnabled;
        UpdatedAt = now;
        UpdatedBy = actor;
        return Result.Success();
    }

    public Result Activate(string actor, DateTimeOffset now) => SetActive(true, actor, now);

    public Result Deactivate(string actor, DateTimeOffset now) =>
        Code == General ? Error.Conflict("Notifications.GeneralRequired", "The General type is the fallback and cannot be deactivated.") : SetActive(false, actor, now);

    public Result EnsureDeletable() =>
        IsSystem ? Error.Conflict("Notifications.SystemType", "System notification types cannot be deleted.") : Result.Success();

    private Result SetActive(bool active, string actor, DateTimeOffset now)
    {
        (IsActive, UpdatedAt, UpdatedBy) = (active, now, actor);
        return Result.Success();
    }

    private static Error Invalid(string key, string message) =>
        Error.Validation("Notifications.InvalidType", message, new Dictionary<string, string[]> { [key] = [message] });

    [GeneratedRegex("^[A-Za-z][A-Za-z0-9-]{1,40}$")]
    private static partial Regex CodePattern();
}

public sealed record NotificationTypeData(
    LocalizedText Name, LocalizedText? Description, string Icon, NotificationTone Tone, bool EmailEnabled, bool SmsEnabled);

/// <summary>Channel decision for a delivery, given the (resolved) type and the contact details available.</summary>
public static class DeliveryChannels
{
    public static (bool Email, bool Sms) For(NotificationType type, string? email, string? mobile) =>
        (type.EmailEnabled && !string.IsNullOrWhiteSpace(email), type.SmsEnabled && !string.IsNullOrWhiteSpace(mobile));
}
