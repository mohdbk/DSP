using Dsp.Platform.Application.Lists;
using Dsp.Platform.Web.Lists;
using Dsp.Access.Application.Audit;
using Dsp.Access.Application.Roles;
using Dsp.Access.Application.Staff;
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

        // Every staff member may read their own access (the back office uses it to show/hide features). Loading it also
        // records them in the staff directory, so colleagues can pick them when assigning work.
        group.MapGet("/me", async (IQueryHandler<GetMyAccessQuery, MeDto> handler, ICommandHandler<RecordStaffSignInCommand, Unit> record, CancellationToken ct) =>
            {
                await record.Handle(new RecordStaffSignInCommand(), ct);
                return (await handler.Handle(new GetMyAccessQuery(), ct)).ToHttp();
            })
            .RequireAuthorization(DspPolicies.Staff);

        // The staff directory: every staff member may search it (the "assign to" pickers); managing it is an access task.
        var staff = group.MapGroup("/staff");

        staff.MapGet("/", (ListQuery list, IListExecutor lists, IQueryHandler<ListStaffQuery, IReadOnlyList<StaffMemberDto>> handler, CancellationToken ct) =>
                handler.Handle(new ListStaffQuery(), ct).ToListHttpAsync(StaffLists.Members, list, lists, ct))
            .RequireAuthorization(DspPolicies.Staff);

        staff.MapPost("/", async (StaffMemberInput input, ICommandHandler<AddStaffMemberCommand, StaffMemberDto> handler, CancellationToken ct) =>
                (await handler.Handle(new AddStaffMemberCommand(input), ct)).ToHttp(s => TypedResults.Created($"/api/access/staff/{s.Id}", s)))
            .RequirePermission(Permissions.Access.ManageAssignments);

        staff.MapPut("/{id:guid}", async (Guid id, StaffMemberInput input, ICommandHandler<UpdateStaffMemberCommand, StaffMemberDto> handler, CancellationToken ct) =>
                (await handler.Handle(new UpdateStaffMemberCommand(id, input), ct)).ToHttp())
            .RequirePermission(Permissions.Access.ManageAssignments);

        staff.MapPut("/{id:guid}/active", async (Guid id, StaffActiveInput input, ICommandHandler<SetStaffMemberActiveCommand, StaffMemberDto> handler, CancellationToken ct) =>
                (await handler.Handle(new SetStaffMemberActiveCommand(id, input.IsActive), ct)).ToHttp())
            .RequirePermission(Permissions.Access.ManageAssignments);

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

        // Entries moved out of the log by the retention policy (read-only, same fields).
        audit.MapGet("/archive", async (ListQuery list, IQueryHandler<SearchAuditQuery, ListPage<AuditEntryDto>> handler, CancellationToken ct) =>
                (await handler.Handle(new SearchAuditQuery(list.Request, Archive: true), ct)).ToHttp())
            .RequirePermission(Permissions.Audit.View);

        audit.MapGet("/archive/{id:guid}", async (Guid id, IQueryHandler<GetAuditEntryQuery, AuditEntryDetailDto> handler, CancellationToken ct) =>
                (await handler.Handle(new GetAuditEntryQuery(id, Archive: true), ct)).ToHttp())
            .RequirePermission(Permissions.Audit.View);

        // How long entries are kept: years in the log, then years in the archive (empty = for good). Applied daily.
        audit.MapGet("/retention", async (IQueryHandler<GetAuditRetentionQuery, AuditRetentionDto> handler, CancellationToken ct) =>
                (await handler.Handle(new GetAuditRetentionQuery(), ct)).ToHttp())
            .RequirePermission(Permissions.Audit.View);

        audit.MapPut("/retention", async (AuditRetentionInput input, ICommandHandler<UpdateAuditRetentionCommand, AuditRetentionDto> handler, CancellationToken ct) =>
                (await handler.Handle(new UpdateAuditRetentionCommand(input), ct)).ToHttp())
            .RequirePermission(Permissions.Audit.ManageRetention);

        audit.MapPost("/retention/apply", async (ICommandHandler<ApplyAuditRetentionCommand, AuditRetentionRunDto> handler, CancellationToken ct) =>
                (await handler.Handle(new ApplyAuditRetentionCommand(), ct)).ToHttp())
            .RequirePermission(Permissions.Audit.ManageRetention);
    }
}
