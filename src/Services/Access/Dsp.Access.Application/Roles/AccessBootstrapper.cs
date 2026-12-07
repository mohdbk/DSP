using Dsp.Access.Domain.Roles;
using Dsp.Contracts.Access;
using Dsp.Platform.Application.Abstractions;
using Dsp.Platform.Domain.Localization;

namespace Dsp.Access.Application.Roles;

public sealed class AccessOptions
{
    public const string SectionName = "Access";

    /// <summary>Principals that always hold platform-admin (break-glass / first administrator).</summary>
    public List<BootstrapPrincipal> BootstrapAdmins { get; set; } = [];
}

public sealed class BootstrapPrincipal
{
    public PrincipalType Type { get; set; } = PrincipalType.Group;
    public string Id { get; set; } = string.Empty;
    public string? Name { get; set; }
}

/// <summary>Ensures the system roles exist, platform-admin holds the full catalogue, and bootstrap admins are assigned.</summary>
/// System roles are seeded with English and Arabic names; with more required languages, administrators add the translations
/// (bootstrap never rejects its own seed because of later-enabled languages).
public sealed class AccessBootstrapper(IAccessRepository repository, IUnitOfWork unitOfWork, TimeProvider clock)
{
    public const string OfficerCode = "officer";

    /// <summary>The languages the seed texts are written in.</summary>
    private static readonly string[] SeedLanguages = ["en", "ar"];

    private static readonly string[] OfficerPermissions =
    [
        Permissions.Dashboard.View, Permissions.Applications.View, Permissions.Tasks.View, Permissions.Tasks.Work,
        Permissions.Documents.View, Permissions.Payments.View,
    ];

    public async Task RunAsync(AccessOptions options, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var known = AccessMapping.KnownPermissions;

        var admin = await repository.GetRoleByCodeAsync(Role.PlatformAdminCode, cancellationToken);
        if (admin is null)
        {
            admin = Role.Create(Role.PlatformAdminCode,
                LocalizedText.Of(("en", "Platform administrator"), ("ar", "مسؤول المنصة")),
                LocalizedText.Of(("en", "Full access to every back-office feature."), ("ar", "صلاحية كاملة على جميع خصائص المكتب الخلفي.")),
                known, known, SeedLanguages, isSystem: true, "system", now).Value;
            repository.AddRole(admin);
        }
        else
        {
            admin.SyncWithCatalogue(known, now);
        }

        if (await repository.GetRoleByCodeAsync(OfficerCode, cancellationToken) is null)
        {
            repository.AddRole(Role.Create(OfficerCode,
                LocalizedText.Of(("en", "Officer"), ("ar", "موظف")),
                LocalizedText.Of(("en", "Reviews applications and works tasks."), ("ar", "يراجع الطلبات وينجز المهام.")),
                OfficerPermissions, known, SeedLanguages, isSystem: true, "system", now).Value);
        }

        foreach (var principal in options.BootstrapAdmins.Where(p => !string.IsNullOrWhiteSpace(p.Id)))
        {
            if (!await repository.AssignmentExistsAsync(admin.Id, principal.Type, principal.Id.Trim(), cancellationToken))
            {
                repository.AddAssignment(RoleAssignment.Create(admin.Id, principal.Type, principal.Id, principal.Name, "bootstrap", now).Value);
            }
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
