using Dsp.Contracts.Notifications;
using Dsp.Notifications.Domain.Notifications;
using Dsp.Platform.Application.Abstractions;
using Dsp.Platform.Application.Messaging;
using Dsp.Platform.Domain;
using Dsp.Platform.Domain.Localization;

namespace Dsp.Notifications.Application.Notifications;

public interface INotificationTypeRepository
{
    Task<NotificationType?> GetAsync(string code, CancellationToken cancellationToken);
    Task<IReadOnlyList<NotificationType>> ListAsync(bool activeOnly, CancellationToken cancellationToken);
    Task<bool> IsInUseAsync(string code, CancellationToken cancellationToken);
    void Add(NotificationType type);
    void Remove(NotificationType type);
}

public sealed record NotificationTypeDto(string Code, LocalizedText Name, LocalizedText? Description, string Icon, string Tone, bool IsActive);

public sealed record NotificationTypeAdminDto(
    string Code, LocalizedText Name, LocalizedText? Description, string Icon, string Tone, bool EmailEnabled, bool SmsEnabled,
    bool IsActive, bool IsSystem, DateTimeOffset UpdatedAt, string UpdatedBy);

public sealed record NotificationTypeInput(
    string? Code, LocalizedText? Name, LocalizedText? Description, string? Icon, string? Tone, bool? EmailEnabled, bool? SmsEnabled);

internal static class NotificationTypeMapping
{
    public static NotificationTypeDto ToDto(this NotificationType t) =>
        new(t.Code, t.Name, t.Description, t.Icon, t.Tone.ToString(), t.IsActive);

    public static NotificationTypeAdminDto ToAdmin(this NotificationType t) =>
        new(t.Code, t.Name, t.Description, t.Icon, t.Tone.ToString(), t.EmailEnabled, t.SmsEnabled, t.IsActive, t.IsSystem, t.UpdatedAt, t.UpdatedBy);

    public static Result<NotificationTypeData> ToData(this NotificationTypeInput i)
    {
        if (!Enum.TryParse<NotificationTone>(i.Tone ?? nameof(NotificationTone.Neutral), ignoreCase: true, out var tone))
        {
            return Error.Validation("Notifications.InvalidType", $"Unknown tone '{i.Tone}'.",
                new Dictionary<string, string[]> { ["tone"] = [$"Unknown tone '{i.Tone}'."] });
        }

        return new NotificationTypeData(i.Name ?? LocalizedText.Empty, i.Description, i.Icon?.Trim() ?? string.Empty, tone,
            i.EmailEnabled ?? true, i.SmsEnabled ?? false);
    }
}

internal static class NotificationTypeErrors
{
    public static Error NotFound(string code) => Error.NotFound("Notifications.TypeNotFound", $"Notification type '{code}' was not found.");

    public static Error Duplicate(string code) => Error.Conflict("Notifications.DuplicateType", $"Notification type '{code}' already exists.");

    public static Error InUse(string code) =>
        Error.Conflict("Notifications.TypeInUse", $"Notification type '{code}' is used by existing notifications; deactivate it instead.");
}

/// <summary>Resolves the type to deliver with: the requested code if it exists and is active, otherwise "General".</summary>
public sealed class NotificationTypeResolver(INotificationTypeRepository types)
{
    /// <summary>Used only when the database has no General type (e.g. before seeding): in-app + email.</summary>
    private static readonly NotificationType Fallback = NotificationType.Create(
        NotificationType.General, new NotificationTypeData(LocalizedText.Of(("en", "General")), null, "bell", NotificationTone.Neutral, true, false),
        isSystem: true, [], "system", DateTimeOffset.UnixEpoch).Value;

    public async Task<NotificationType> ResolveAsync(string? code, CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(code) && await types.GetAsync(code, cancellationToken) is { IsActive: true } requested)
        {
            return requested;
        }

        return await types.GetAsync(NotificationType.General, cancellationToken) ?? Fallback;
    }
}

// ---------- Queries ----------

public sealed record ListNotificationTypesQuery(bool IncludeInactive) : IQuery<IReadOnlyList<NotificationTypeAdminDto>>;

internal sealed class ListNotificationTypesHandler(INotificationTypeRepository types) : IQueryHandler<ListNotificationTypesQuery, IReadOnlyList<NotificationTypeAdminDto>>
{
    public async Task<Result<IReadOnlyList<NotificationTypeAdminDto>>> Handle(ListNotificationTypesQuery query, CancellationToken cancellationToken) =>
        (await types.ListAsync(activeOnly: !query.IncludeInactive, cancellationToken)).Select(t => t.ToAdmin()).ToList();
}

// ---------- Commands ----------

public sealed record CreateNotificationTypeCommand(NotificationTypeInput Input) : ICommand<NotificationTypeAdminDto>;

internal sealed class CreateNotificationTypeHandler(
    INotificationTypeRepository types, LanguageSettings languages, ICurrentUser user, IEventBus bus, IUnitOfWork uow, TimeProvider clock)
    : ICommandHandler<CreateNotificationTypeCommand, NotificationTypeAdminDto>
{
    public async Task<Result<NotificationTypeAdminDto>> Handle(CreateNotificationTypeCommand command, CancellationToken cancellationToken)
    {
        var code = command.Input.Code?.Trim() ?? string.Empty;
        if (code.Length > 0 && await types.GetAsync(code, cancellationToken) is not null)
        {
            return NotificationTypeErrors.Duplicate(code);
        }

        var data = command.Input.ToData();
        if (data.IsFailure)
        {
            return data.Error;
        }

        var now = clock.GetUtcNow();
        var type = NotificationType.Create(code, data.Value, isSystem: false, languages.RequiredCodes, user.UserId, now);
        if (type.IsFailure)
        {
            return type.Error;
        }

        types.Add(type.Value);
        await bus.PublishAsync(new NotificationTypesChanged(now), cancellationToken);
        await uow.SaveChangesAsync(cancellationToken);
        return type.Value.ToAdmin();
    }
}

public sealed record UpdateNotificationTypeCommand(string Code, NotificationTypeInput Input) : ICommand<NotificationTypeAdminDto>;

internal sealed class UpdateNotificationTypeHandler(
    INotificationTypeRepository types, LanguageSettings languages, ICurrentUser user, IEventBus bus, IUnitOfWork uow, TimeProvider clock)
    : ICommandHandler<UpdateNotificationTypeCommand, NotificationTypeAdminDto>
{
    public async Task<Result<NotificationTypeAdminDto>> Handle(UpdateNotificationTypeCommand command, CancellationToken cancellationToken)
    {
        var type = await types.GetAsync(command.Code, cancellationToken);
        if (type is null)
        {
            return NotificationTypeErrors.NotFound(command.Code);
        }

        var data = command.Input.ToData();
        if (data.IsFailure)
        {
            return data.Error;
        }

        var now = clock.GetUtcNow();
        var updated = type.Update(data.Value, languages.RequiredCodes, user.UserId, now);
        if (updated.IsFailure)
        {
            return updated.Error;
        }

        await bus.PublishAsync(new NotificationTypesChanged(now), cancellationToken);
        await uow.SaveChangesAsync(cancellationToken);
        return type.ToAdmin();
    }
}

public enum NotificationTypeAction
{
    Activate,
    Deactivate,
    Delete,
}

public sealed record NotificationTypeActionCommand(string Code, NotificationTypeAction Action) : ICommand<Unit>;

internal sealed class NotificationTypeActionHandler(
    INotificationTypeRepository types, ICurrentUser user, IEventBus bus, IUnitOfWork uow, TimeProvider clock)
    : ICommandHandler<NotificationTypeActionCommand, Unit>
{
    public async Task<Result<Unit>> Handle(NotificationTypeActionCommand command, CancellationToken cancellationToken)
    {
        var type = await types.GetAsync(command.Code, cancellationToken);
        if (type is null)
        {
            return NotificationTypeErrors.NotFound(command.Code);
        }

        var now = clock.GetUtcNow();
        Result result;
        switch (command.Action)
        {
            case NotificationTypeAction.Activate:
                result = type.Activate(user.UserId, now);
                break;
            case NotificationTypeAction.Deactivate:
                result = type.Deactivate(user.UserId, now);
                break;
            default:
                result = type.EnsureDeletable();
                if (result.IsSuccess && await types.IsInUseAsync(type.Code, cancellationToken))
                {
                    result = NotificationTypeErrors.InUse(type.Code);
                }

                if (result.IsSuccess)
                {
                    types.Remove(type);
                }

                break;
        }

        if (result.IsFailure)
        {
            return result.Error;
        }

        await bus.PublishAsync(new NotificationTypesChanged(now), cancellationToken);
        await uow.SaveChangesAsync(cancellationToken);
        return Unit.Value;
    }
}

/// <summary>Adds missing system types (application statuses + General). Never overwrites admin edits.</summary>
public sealed class NotificationTypeSeeder(INotificationTypeRepository types, IUnitOfWork uow, TimeProvider clock)
{
    private static readonly (string Code, string Icon, NotificationTone Tone, string En, string Ar)[] SystemTypes =
    [
        ("Submitted", "paper-plane", NotificationTone.Info, "Application received", "تم استلام الطلب"),
        ("PendingPayment", "credit-card", NotificationTone.Warning, "Payment required", "مطلوب سداد الرسوم"),
        ("UnderReview", "hourglass", NotificationTone.Info, "Application under review", "الطلب قيد المراجعة"),
        ("ReturnedForCorrection", "pencil", NotificationTone.Warning, "Correction required", "مطلوب تعديل الطلب"),
        ("Approved", "check-circle", NotificationTone.Success, "Application approved", "تمت الموافقة على الطلب"),
        ("Rejected", "x-circle", NotificationTone.Danger, "Application rejected", "تم رفض الطلب"),
        ("Cancelled", "prohibit", NotificationTone.Neutral, "Application cancelled", "تم إلغاء الطلب"),
        (NotificationType.General, "bell", NotificationTone.Neutral, "General", "عام"),
    ];

    public async Task SeedAsync(CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        foreach (var (code, icon, tone, en, ar) in SystemTypes)
        {
            if (await types.GetAsync(code, cancellationToken) is not null)
            {
                continue;
            }

            var data = new NotificationTypeData(LocalizedText.Of(("en", en), ("ar", ar)), null, icon, tone, EmailEnabled: true, SmsEnabled: false);
            types.Add(NotificationType.Create(code, data, isSystem: true, ["en", "ar"], "seed", now).Value);
        }

        await uow.SaveChangesAsync(cancellationToken);
    }
}
