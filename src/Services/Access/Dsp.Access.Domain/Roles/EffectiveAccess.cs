namespace Dsp.Access.Domain.Roles;

/// <summary>The roles and permissions a staff member effectively holds.</summary>
public sealed record EffectiveAccess(IReadOnlySet<string> Roles, IReadOnlySet<string> Permissions)
{
    /// <summary>
    /// Pure computation: a user holds every role assigned to any of their identifiers (sub/upn/unique_name)
    /// or to any of their AD groups; their permissions are the union of those roles' permissions.
    /// Identifiers and groups are compared case-insensitively (AD is case-insensitive).
    /// </summary>
    public static EffectiveAccess Compute(
        IEnumerable<Role> roles,
        IEnumerable<RoleAssignment> assignments,
        IEnumerable<string> userIdentifiers,
        IEnumerable<string> groups)
    {
        var ids = userIdentifiers.Where(i => !string.IsNullOrWhiteSpace(i)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var groupSet = groups.Where(g => !string.IsNullOrWhiteSpace(g)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var rolesById = roles.ToDictionary(r => r.Id);

        var granted = assignments
            .Where(a => a.Matches(ids, groupSet))
            .Select(a => rolesById.GetValueOrDefault(a.RoleId))
            .OfType<Role>()
            .DistinctBy(r => r.Id)
            .ToList();

        return new EffectiveAccess(
            granted.Select(r => r.Code).ToHashSet(StringComparer.OrdinalIgnoreCase),
            granted.SelectMany(r => r.Permissions).ToHashSet(StringComparer.Ordinal));
    }
}
