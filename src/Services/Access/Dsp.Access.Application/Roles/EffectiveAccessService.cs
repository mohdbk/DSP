using Dsp.Access.Domain.Roles;

namespace Dsp.Access.Application.Roles;

/// <summary>Computes a principal's effective access from the Access database (no HTTP, no cache).</summary>
public sealed class EffectiveAccessService(IAccessRepository repository)
{
    public async Task<EffectiveAccess> ComputeAsync(IReadOnlyCollection<string> userIdentifiers, IReadOnlyCollection<string> groups, CancellationToken cancellationToken)
    {
        var assignments = await repository.ListAssignmentsForAsync(userIdentifiers, groups, cancellationToken);
        if (assignments.Count == 0)
        {
            return new EffectiveAccess(new HashSet<string>(), new HashSet<string>());
        }

        var roles = await repository.ListRolesAsync(cancellationToken);
        return EffectiveAccess.Compute(roles, assignments, userIdentifiers, groups);
    }
}
