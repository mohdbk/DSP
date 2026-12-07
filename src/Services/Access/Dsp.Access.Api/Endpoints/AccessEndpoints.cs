using Dsp.Platform.Application.Lists;
using Dsp.Platform.Web.Lists;
using Dsp.Access.Application.Audit;
using Dsp.Access.Application.Roles;
using Dsp.Contracts.Access;
using Dsp.Platform.Application.Messaging;
using Dsp.Platform.Web.Auth;
using Dsp.Platform.Web.Endpoints;

namespace Dsp.Access.Api.Endpoints;

internal sealed class AccessEndpoints : IEndpointModule
{
    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/access").WithTags("Access");

        // Every staff member may read their own access (the back office uses it to show/hide features).
        group.MapGet("/me", async (IQueryHandler<GetMyAccessQuery, MeDto> handler, CancellationToken ct) =>
                (await handler.Handle(new GetMyAccessQuery(), ct)).ToHttp())
            .RequireAuthorization(DspPolicies.Staff);

        group.MapGet("/permissions", (ListQuery list, IListExecutor lists, IQueryHandler<ListPermissionsQuery, IReadOnlyList<PermissionDto>> handler, CancellationToken ct) =>
                handler.Handle(new ListPermissionsQuery(), ct).ToListHttpAsync(AccessLists.Permissions, list, lists, ct))
            .RequirePermission(Permissions.Access.View);

        var roles = group.MapGroup("/roles");

        roles.MapGet("/", (ListQuery list, IListExecutor lists, IQueryHandler<ListRolesQuery, IReadOnlyList<RoleDto>> handler, CancellationToken ct) =>
                handler.Handle(new ListRolesQuery(), ct).ToListHttpAsync(AccessLists.Roles, list, lists, ct))
            .RequirePermission(Permissions.Access.View);

        roles.MapPost("/", async (RoleInput input, ICommandHandler<CreateRoleCommand, RoleDto> handler, CancellationToken ct) =>
                (await handler.Handle(new CreateRoleCommand(input), ct)).ToHttp(r => TypedResults.Created($"/api/access/roles/{r.Id}", r)))
            .RequirePermission(Permissions.Access.ManageRoles);

        roles.MapPut("/{id:guid}", async (Guid id, RoleInput input, ICommandHandler<UpdateRoleCommand, RoleDto> handler, CancellationToken ct) =>
                (await handler.Handle(new UpdateRoleCommand(id, input), ct)).ToHttp())
            .RequirePermission(Permissions.Access.ManageRoles);

        roles.MapDelete("/{id:guid}", async (Guid id, ICommandHandler<DeleteRoleCommand, Unit> handler, CancellationToken ct) =>
                (await handler.Handle(new DeleteRoleCommand(id), ct)).ToHttp(_ => TypedResults.NoContent()))
            .RequirePermission(Permissions.Access.ManageRoles);

        var assignments = group.MapGroup("/assignments");

        assignments.MapGet("/", (ListQuery list, IListExecutor lists, IQueryHandler<ListAssignmentsQuery, IReadOnlyList<AssignmentDto>> handler, CancellationToken ct) =>
                handler.Handle(new ListAssignmentsQuery(null), ct).ToListHttpAsync(AccessLists.Assignments, list, lists, ct))
            .RequirePermission(Permissions.Access.View);

        assignments.MapPost("/", async (AssignmentInput input, ICommandHandler<CreateAssignmentCommand, AssignmentDto> handler, CancellationToken ct) =>
                (await handler.Handle(new CreateAssignmentCommand(input), ct)).ToHttp(a => TypedResults.Created($"/api/access/assignments/{a.Id}", a)))
            .RequirePermission(Permissions.Access.ManageAssignments);

        assignments.MapDelete("/{id:guid}", async (Guid id, ICommandHandler<DeleteAssignmentCommand, Unit> handler, CancellationToken ct) =>
                (await handler.Handle(new DeleteAssignmentCommand(id), ct)).ToHttp(_ => TypedResults.NoContent()))
            .RequirePermission(Permissions.Access.ManageAssignments);

        // The audit log: every change saved on the platform (read-only).
        var audit = group.MapGroup("/audit");

        audit.MapGet("/", async (ListQuery list, IQueryHandler<SearchAuditQuery, ListPage<AuditEntryDto>> handler, CancellationToken ct) =>
                (await handler.Handle(new SearchAuditQuery(list.Request), ct)).ToHttp())
            .RequirePermission(Permissions.Audit.View);

        audit.MapGet("/{id:guid}", async (Guid id, IQueryHandler<GetAuditEntryQuery, AuditEntryDetailDto> handler, CancellationToken ct) =>
                (await handler.Handle(new GetAuditEntryQuery(id), ct)).ToHttp())
            .RequirePermission(Permissions.Audit.View);
    }
}
