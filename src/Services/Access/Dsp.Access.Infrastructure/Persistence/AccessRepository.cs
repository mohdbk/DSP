using Dsp.Access.Application.Roles;
using Dsp.Access.Domain.Roles;
using Microsoft.EntityFrameworkCore;

namespace Dsp.Access.Infrastructure.Persistence;

internal sealed class AccessRepository(AccessDbContext db) : IAccessRepository
{
    public Task<Role?> GetRoleAsync(Guid id, CancellationToken cancellationToken) =>
        db.Roles.FirstOrDefaultAsync(r => r.Id == id, cancellationToken);

    public async Task<Role?> GetRoleByCodeAsync(string code, CancellationToken cancellationToken) =>
        db.Roles.Local.FirstOrDefault(r => r.Code == code)
        ?? await db.Roles.FirstOrDefaultAsync(r => r.Code == code, cancellationToken);

    public async Task<IReadOnlyList<Role>> ListRolesAsync(CancellationToken cancellationToken) =>
        await db.Roles.AsNoTracking().OrderBy(r => r.Code).ToListAsync(cancellationToken);

    public Task<bool> RoleCodeExistsAsync(string code, CancellationToken cancellationToken) =>
        db.Roles.AnyAsync(r => r.Code == code, cancellationToken);

    public void AddRole(Role role) => db.Roles.Add(role);

    public void RemoveRole(Role role) => db.Roles.Remove(role);

    public Task<RoleAssignment?> GetAssignmentAsync(Guid id, CancellationToken cancellationToken) =>
        db.Assignments.FirstOrDefaultAsync(a => a.Id == id, cancellationToken);

    public async Task<IReadOnlyList<RoleAssignment>> ListAssignmentsAsync(Guid? roleId, CancellationToken cancellationToken) =>
        await db.Assignments.AsNoTracking()
            .Where(a => roleId == null || a.RoleId == roleId)
            .OrderBy(a => a.PrincipalType).ThenBy(a => a.PrincipalName)
            .ToListAsync(cancellationToken);

    public Task<bool> AssignmentExistsAsync(Guid roleId, PrincipalType type, string principalId, CancellationToken cancellationToken) =>
        db.Assignments.AnyAsync(a => a.RoleId == roleId && a.PrincipalType == type && a.PrincipalId == principalId, cancellationToken);

    public async Task<IReadOnlyList<RoleAssignment>> ListAssignmentsForAsync(
        IReadOnlyCollection<string> userIdentifiers, IReadOnlyCollection<string> groups, CancellationToken cancellationToken)
    {
        // SQL Server's default collation is case-insensitive, matching AD semantics.
        var ids = userIdentifiers.ToList();
        var groupList = groups.ToList();
        return await db.Assignments.AsNoTracking()
            .Where(a => (a.PrincipalType == PrincipalType.User && ids.Contains(a.PrincipalId))
                        || (a.PrincipalType == PrincipalType.Group && groupList.Contains(a.PrincipalId)))
            .ToListAsync(cancellationToken);
    }

    public async Task<Dictionary<Guid, int>> CountAssignmentsByRoleAsync(CancellationToken cancellationToken) =>
        await db.Assignments.GroupBy(a => a.RoleId)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count, cancellationToken);

    public void AddAssignment(RoleAssignment assignment) => db.Assignments.Add(assignment);

    public void RemoveAssignment(RoleAssignment assignment) => db.Assignments.Remove(assignment);

    public async Task RemoveAssignmentsForRoleAsync(Guid roleId, CancellationToken cancellationToken)
    {
        var assignments = await db.Assignments.Where(a => a.RoleId == roleId).ToListAsync(cancellationToken);
        db.Assignments.RemoveRange(assignments);
    }
}
