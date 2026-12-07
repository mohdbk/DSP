using Dsp.Platform.Domain.Localization;
using Dsp.Notifications.Domain.Notifications;
using Dsp.Platform.Application.Lists;

namespace Dsp.Notifications.Application.Notifications;

/// <summary>Sortable / filterable fields of notification lists. The unread count is the "read" facet (value "false").</summary>
public static class NotificationLists
{
    public static readonly ListSpec<Notification> Mine = new ListSpec<Notification>()
        .Sort("createdAt", n => n.CreatedAt)
        .DefaultSort("-createdAt")
        .Filter("read", (q, values) => bool.TryParse(values[0], out var read) ? q.Where(n => (n.ReadAt != null) == read) : q)
        .FilterIn("type", n => n.Type)
        .RangeDate("createdAt", n => n.CreatedAt)
        .Facet("read", n => n.ReadAt != null)
        .Facet("type", n => n.Type);

    public static readonly ListSpec<NotificationTypeAdminDto> Types = new ListSpec<NotificationTypeAdminDto>()
        .Search((q, text) => q.Where(t => t.Code.Contains(text, StringComparison.OrdinalIgnoreCase) || t.Name.Values.Values.Any(v => v.Contains(text, StringComparison.OrdinalIgnoreCase))))
        .Sort("code", t => t.Code)
        .Sort("name", t => RequestLanguage.Pick(t.Name))
        .DefaultSort("code")
        .FilterBool("isActive", t => t.IsActive)
        .FilterBool("isSystem", t => t.IsSystem)
        .FilterIn("tone", t => t.Tone)
        .Facet("tone", t => t.Tone);

    public static readonly ListSpec<NotificationTypeDto> PublicTypes = new ListSpec<NotificationTypeDto>()
        .Search((q, text) => q.Where(t => t.Code.Contains(text, StringComparison.OrdinalIgnoreCase) || t.Name.Values.Values.Any(v => v.Contains(text, StringComparison.OrdinalIgnoreCase))))
        .Sort("code", t => t.Code)
        .DefaultSort("code")
        .FilterIn("code", t => t.Code);

    public static readonly ListSpec<string> Icons = new ListSpec<string>()
        .Search((q, text) => q.Where(i => i.Contains(text, StringComparison.OrdinalIgnoreCase)))
        .Sort("name", i => i);
}
