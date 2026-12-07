using Dsp.Access.Domain.Roles;

namespace Dsp.Access.Application.Roles;

public interface IAccessRepository
{
    Task<Role?> GetRoleAsync(Guid id, CancellationToken cancellationToken);
    Task<Role?> GetRoleByCodeAsync(string code, CancellationToken cancellationToken);
    Task<IReadOnlyList<Role>> ListRolesAsync(CancellationToken cancellationToken);
    Task<bool> RoleCodeExistsAsync(string code, CancellationToken cancellationToken);
    void AddRole(Role role);
    void RemoveRole(Role role);

    Task<RoleAssignment?> GetAssignmentAsync(Guid id, CancellationToken cancellationToken);
    Task<IReadOnlyList<RoleAssignment>> ListAssignmentsAsync(Guid? roleId, CancellationToken cancellationToken);
    Task<bool> AssignmentExistsAsync(Guid roleId, PrincipalType type, string principalId, CancellationToken cancellationToken);

    /// <summary>Assignments for any of the given user identifiers (User) or groups (Group), case-insensitive.</summary>
    Task<IReadOnlyList<RoleAssignment>> ListAssignmentsForAsync(IReadOnlyCollection<string> userIdentifiers, IReadOnlyCollection<string> groups, CancellationToken cancellationToken);

    Task<Dictionary<Guid, int>> CountAssignmentsByRoleAsync(CancellationToken cancellationToken);
    void AddAssignment(RoleAssignment assignment);
    void RemoveAssignment(RoleAssignment assignment);
    Task RemoveAssignmentsForRoleAsync(Guid roleId, CancellationToken cancellationToken);
}

/// <summary>Every identifier the caller's token carries (sub, upn, unique_name) and their AD groups.</summary>
public interface ICallerIdentity
{
    IReadOnlyList<string> Identifiers { get; }
    IReadOnlyList<string> Groups { get; }
}
