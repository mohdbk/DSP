using Dsp.Contracts.Access;
using Dsp.Platform.Application.Abstractions;
using Dsp.Platform.Application.Messaging;
using Dsp.Platform.Domain;

namespace Dsp.Access.Application.Roles;

public sealed record GetMyAccessQuery : IQuery<MeDto>;

internal sealed class GetMyAccessHandler(IAccessResolver access, ICurrentUser user, ICallerIdentity caller) : IQueryHandler<GetMyAccessQuery, MeDto>
{
    public async Task<Result<MeDto>> Handle(GetMyAccessQuery query, CancellationToken cancellationToken)
    {
        var current = await access.GetCurrentAsync(cancellationToken);
        return new MeDto(
            user.UserId,
            user.Name,
            caller.Groups,
            [.. current.Roles.Order(StringComparer.Ordinal)],
            [.. current.Permissions.Order(StringComparer.Ordinal)]);
    }
}

public sealed record ListPermissionsQuery : IQuery<IReadOnlyList<PermissionDto>>;

internal sealed class ListPermissionsHandler : IQueryHandler<ListPermissionsQuery, IReadOnlyList<PermissionDto>>
{
    public Task<Result<IReadOnlyList<PermissionDto>>> Handle(ListPermissionsQuery query, CancellationToken cancellationToken) =>
        Task.FromResult(Result.Success<IReadOnlyList<PermissionDto>>(
            [.. Permissions.All.Select(p => new PermissionDto(p.Code, p.Group, p.Name))]));
}

public sealed record ListRolesQuery : IQuery<IReadOnlyList<RoleDto>>;

internal sealed class ListRolesHandler(IAccessRepository repository) : IQueryHandler<ListRolesQuery, IReadOnlyList<RoleDto>>
{
    public async Task<Result<IReadOnlyList<RoleDto>>> Handle(ListRolesQuery query, CancellationToken cancellationToken)
    {
        var roles = await repository.ListRolesAsync(cancellationToken);
        var counts = await repository.CountAssignmentsByRoleAsync(cancellationToken);
        return roles.Select(r => r.ToDto(counts.GetValueOrDefault(r.Id))).ToList();
    }
}

public sealed record ListAssignmentsQuery(Guid? RoleId) : IQuery<IReadOnlyList<AssignmentDto>>;

internal sealed class ListAssignmentsHandler(IAccessRepository repository) : IQueryHandler<ListAssignmentsQuery, IReadOnlyList<AssignmentDto>>
{
    public async Task<Result<IReadOnlyList<AssignmentDto>>> Handle(ListAssignmentsQuery query, CancellationToken cancellationToken)
    {
        var assignments = await repository.ListAssignmentsAsync(query.RoleId, cancellationToken);
        var codes = (await repository.ListRolesAsync(cancellationToken)).ToDictionary(r => r.Id, r => r.Code);
        return assignments.Select(a => a.ToDto(codes.GetValueOrDefault(a.RoleId, "?"))).ToList();
    }
}
