using Dsp.Platform.Domain.Localization;
using Dsp.Platform.Application.Lists;

namespace Dsp.Access.Application.Roles;

/// <summary>Sortable / filterable fields of access lists.</summary>
public static class AccessLists
{
    public static readonly ListSpec<PermissionDto> Permissions = new ListSpec<PermissionDto>()
        .Search((q, text) => q.Where(p => p.Code.Contains(text, StringComparison.OrdinalIgnoreCase) || p.Name.Values.Any(v => v.Contains(text, StringComparison.OrdinalIgnoreCase))))
        .Sort("code", p => p.Code)
        .Sort("group", p => p.Group)
        .FilterIn("group", p => p.Group)
        .Facet("group", p => p.Group);

    public static readonly ListSpec<RoleDto> Roles = new ListSpec<RoleDto>()
        .Search((q, text) => q.Where(r => r.Code.Contains(text, StringComparison.OrdinalIgnoreCase) || r.Name.Values.Values.Any(v => v.Contains(text, StringComparison.OrdinalIgnoreCase))))
        .Sort("code", r => r.Code)
        .Sort("name", r => RequestLanguage.Pick(r.Name))
        .Sort("assignmentCount", r => r.AssignmentCount)
        .DefaultSort("code")
        .FilterBool("isSystem", r => r.IsSystem)
        .Filter("permission", (q, values) => q.Where(r => r.Permissions.Any(p => values.Contains(p))));

    public static readonly ListSpec<AssignmentDto> Assignments = new ListSpec<AssignmentDto>()
        .Search((q, text) => q.Where(a => a.PrincipalName.Contains(text, StringComparison.OrdinalIgnoreCase) || a.PrincipalId.Contains(text, StringComparison.OrdinalIgnoreCase)
            || a.RoleCode.Contains(text, StringComparison.OrdinalIgnoreCase)))
        .Sort("createdAt", a => a.CreatedAt)
        .Sort("principalName", a => a.PrincipalName)
        .Sort("roleCode", a => a.RoleCode)
        .DefaultSort("roleCode", "principalName")
        .Filter("roleId", (q, values) => q.Where(a => values.Contains(a.RoleId.ToString())))
        .FilterIn("roleCode", a => a.RoleCode)
        .FilterEnum("principalType", (AssignmentDto a) => a.PrincipalType)
        .Facet("roleCode", a => a.RoleCode)
        .Facet("principalType", a => a.PrincipalType);
}
