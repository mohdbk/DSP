namespace Dsp.Contracts.Access;

/// <summary>
/// The catalogue of back-office permissions. Permissions are fixed in code (each guards concrete endpoints);
/// roles are created at runtime in the Access service and mapped to any set of these permissions.
/// Naming: {area}.{action}. Never rename a code — roles reference it — add a new one and retire the old.
/// </summary>
public static class Permissions
{
    public static class Dashboard
    {
        public const string View = "dashboard.view";
    }

    public static class Catalog
    {
        public const string View = "catalog.view";
        public const string Edit = "catalog.edit";
        public const string Publish = "catalog.publish";
    }

    public static class Applications
    {
        public const string View = "applications.view";
    }

    public static class Tasks
    {
        public const string View = "tasks.view";
        public const string Work = "tasks.work";
        public const string Reassign = "tasks.reassign";
    }

    public static class Payments
    {
        public const string View = "payments.view";
    }

    public static class Documents
    {
        public const string View = "documents.view";
        public const string ManageCertificates = "certificates.manage";
    }

    public static class Workflows
    {
        public const string View = "workflows.view";
        public const string Design = "workflows.design";
        public const string Publish = "workflows.publish";
        public const string ManageCalendar = "workflows.calendar.manage";
        public const string ManageConnectors = "workflows.connectors.manage";
    }

    public static class Content
    {
        public const string View = "content.view";
        public const string Edit = "content.edit";
    }

    public static class Reference
    {
        public const string Manage = "reference.manage";
    }

    public static class Localization
    {
        public const string View = "localization.view";
        public const string Edit = "localization.edit";
    }

    public static class Notifications
    {
        public const string Manage = "notifications.manage";
    }

    public static class Access
    {
        public const string View = "access.view";
        public const string ManageRoles = "access.roles.manage";
        public const string ManageAssignments = "access.assignments.manage";
    }

    public static class Audit
    {
        public const string View = "audit.view";
        public const string ManageRetention = "audit.retention.manage";
    }

    public static class Registry
    {
        public const string View = "registry.view";
        public const string Manage = "registry.manage";
        public const string ManageTypes = "registry.types.manage";
    }

    private static Dictionary<string, string> Names(string en, string ar) => new() { ["en"] = en, ["ar"] = ar };

    public static readonly IReadOnlyList<PermissionDefinition> All =
    [
        new(Dashboard.View, "Dashboard", Names(en: "View dashboard", ar: "عرض لوحة المعلومات")),
        new(Catalog.View, "Catalog", Names(en: "View service catalogue administration", ar: "عرض إدارة دليل الخدمات")),
        new(Catalog.Edit, "Catalog", Names(en: "Create and edit service drafts", ar: "إنشاء وتعديل مسودات الخدمات")),
        new(Catalog.Publish, "Catalog", Names(en: "Publish, activate and deactivate services", ar: "نشر الخدمات وتفعيلها وإيقافها")),
        new(Applications.View, "Applications", Names(en: "View all applications", ar: "عرض جميع الطلبات")),
        new(Tasks.View, "Tasks", Names(en: "View task inbox", ar: "عرض صندوق المهام")),
        new(Tasks.Work, "Tasks", Names(en: "Claim and complete tasks", ar: "استلام المهام وإنجازها")),
        new(Tasks.Reassign, "Tasks", Names(en: "Reassign tasks to other officers", ar: "إعادة إسناد المهام")),
        new(Payments.View, "Payments", Names(en: "View payments", ar: "عرض المدفوعات")),
        new(Documents.View, "Documents", Names(en: "View applicants' documents", ar: "عرض مستندات المتعاملين")),
        new(Documents.ManageCertificates, "Documents", Names(en: "Manage certificate layouts and revoke certificates", ar: "إدارة قوالب الشهادات وإلغاء الشهادات")),
        new(Workflows.View, "Workflows", Names(en: "View workflows", ar: "عرض مسارات العمل")),
        new(Workflows.Design, "Workflows", Names(en: "Design workflows", ar: "تصميم مسارات العمل")),
        new(Workflows.Publish, "Workflows", Names(en: "Publish workflows", ar: "نشر مسارات العمل")),
        new(Workflows.ManageCalendar, "Workflows", Names(en: "Manage the working calendar (working days, hours, holidays)", ar: "إدارة تقويم العمل (أيام وساعات العمل والعطل)")),
        new(Workflows.ManageConnectors, "Workflows", Names(en: "Manage connections to external systems used by processes", ar: "إدارة الاتصال بالأنظمة الخارجية المستخدمة في الإجراءات")),
        new(Content.View, "Content", Names(en: "View portal content", ar: "عرض محتوى البوابة")),
        new(Content.Edit, "Content", Names(en: "Manage portal content (hero slides, media)", ar: "إدارة محتوى البوابة (الشرائح والوسائط)")),
        new(Localization.View, "Localization", Names(en: "View languages and translations", ar: "عرض اللغات والترجمات")),
        new(Localization.Edit, "Localization", Names(en: "Manage languages and translations", ar: "إدارة اللغات والترجمات")),
        new(Notifications.Manage, "Notifications", Names(en: "Manage notification types", ar: "إدارة أنواع الإشعارات")),
        new(Access.View, "Access", Names(en: "View roles and assignments", ar: "عرض الأدوار والصلاحيات")),
        new(Access.ManageRoles, "Access", Names(en: "Create and edit roles", ar: "إنشاء الأدوار وتعديلها")),
        new(Access.ManageAssignments, "Access", Names(en: "Assign roles to users and groups", ar: "إسناد الأدوار للمستخدمين والمجموعات")),
        new(Audit.View, "Audit", Names(en: "View the audit log of staff and applicant actions", ar: "عرض سجل التدقيق لإجراءات الموظفين والمتعاملين")),
        new(Audit.ManageRetention, "Audit", Names(en: "Set how long the audit log keeps entries", ar: "تحديد مدة الاحتفاظ بسجل التدقيق")),
        new(Reference.Manage, "Reference data", Names(en: "Manage reference lists (legal forms, sectors, emirates…)", ar: "إدارة القوائم المرجعية (الأشكال القانونية والقطاعات والإمارات…)")),
        new(Registry.View, "Registry", Names(en: "View organisations and registry items", ar: "عرض المنشآت وسجلات الترخيص")),
        new(Registry.Manage, "Registry", Names(en: "Verify organisations and change registry items", ar: "التحقق من المنشآت وتعديل سجلات الترخيص")),
        new(Registry.ManageTypes, "Registry", Names(en: "Manage registry item types", ar: "إدارة أنواع السجلات")),
    ];
}

/// <param name="Name">Display name per language code. Add a language by adding its translation here.</param>
public sealed record PermissionDefinition(string Code, string Group, IReadOnlyDictionary<string, string> Name);

/// <summary>Published by the Access service whenever roles, role permissions or assignments change.</summary>
public sealed record AccessChanged(DateTimeOffset ChangedAt);
