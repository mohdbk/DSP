using Dsp.Platform.Domain.Localization;
using Dsp.Platform.Application.Lists;
using Dsp.Platform.Web.Lists;
using Dsp.Contracts.Access;
using Dsp.Platform.Application.Messaging;
using Dsp.Platform.Web.Auth;
using Dsp.Platform.Web.Endpoints;
using Dsp.Workflow.Application.Tasks;
using Dsp.Workflow.Domain.Tasks;

namespace Dsp.Workflow.Api.Endpoints;

internal sealed class TaskEndpoints : IEndpointModule
{
    public sealed record CompleteTaskRequest(string? Outcome, string? Note, string[]? Reasons = null, string[]? CorrectionFields = null);

    /// <summary>Who gets the task. <c>Names</c> (per language, from the staff directory) wins over the single <c>UserName</c>.</summary>
    public sealed record AssignTaskRequest(string? UserId, string? UserName, LocalizedText? Names = null);

    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        var tasks = app.MapGroup("/api/workflow/tasks").WithTags("Task inbox");

        // The platform list query (q, sort, page, pageSize, f.<field>, facets) over a scope: mine | available | all.
        tasks.MapGet("/", async (
                string? scope, ListQuery list,
                IQueryHandler<ListTasksQuery, ListPage<HumanTaskDto>> handler, CancellationToken ct) =>
            {
                TaskScope? parsedScope = Enum.TryParse<TaskScope>(scope, ignoreCase: true, out var sc) ? sc : null;
                if (scope is not null && parsedScope is null)
                {
                    return TypedResults.Problem("Invalid scope (mine, available or all).", statusCode: StatusCodes.Status400BadRequest);
                }

                return (await handler.Handle(new ListTasksQuery(parsedScope ?? TaskScope.Mine, list.Request), ct)).ToHttp();
            })
            .RequirePermission(Permissions.Tasks.View);

        tasks.MapGet("/counts", async (IQueryHandler<GetTaskCountsQuery, TaskCountsDto> handler, CancellationToken ct) =>
                (await handler.Handle(new GetTaskCountsQuery(), ct)).ToHttp())
            .RequirePermission(Permissions.Tasks.View);

        tasks.MapPost("/next", async (ICommandHandler<ClaimNextTaskCommand, HumanTaskDto> handler, CancellationToken ct) =>
                (await handler.Handle(new ClaimNextTaskCommand(), ct)).ToHttp())
            .RequirePermission(Permissions.Tasks.Work);

        tasks.MapGet("/{id:guid}", async (Guid id, IQueryHandler<GetTaskQuery, HumanTaskDto> handler, CancellationToken ct) =>
            (await handler.Handle(new GetTaskQuery(id), ct)).ToHttp())
            .RequirePermission(Permissions.Tasks.View);

        tasks.MapPost("/{id:guid}/claim", async (Guid id, ICommandHandler<ClaimTaskCommand, Unit> handler, CancellationToken ct) =>
            (await handler.Handle(new ClaimTaskCommand(id), ct)).ToHttp(_ => TypedResults.NoContent()))
            .RequirePermission(Permissions.Tasks.Work);

        tasks.MapPost("/{id:guid}/release", async (Guid id, ICommandHandler<ReleaseTaskCommand, Unit> handler, CancellationToken ct) =>
            (await handler.Handle(new ReleaseTaskCommand(id), ct)).ToHttp(_ => TypedResults.NoContent()))
            .RequirePermission(Permissions.Tasks.Work);

        tasks.MapPost("/{id:guid}/complete", async (Guid id, CompleteTaskRequest request, ICommandHandler<CompleteTaskCommand, Unit> handler, CancellationToken ct) =>
            (await handler.Handle(new CompleteTaskCommand(id, request.Outcome ?? string.Empty, request.Note, request.Reasons, request.CorrectionFields), ct)).ToHttp(_ => TypedResults.NoContent()))
            .RequirePermission(Permissions.Tasks.Work);

        tasks.MapPost("/{id:guid}/assign", async (Guid id, AssignTaskRequest request, ICommandHandler<AssignTaskCommand, Unit> handler, CancellationToken ct) =>
            (await handler.Handle(new AssignTaskCommand(id, request.UserId ?? string.Empty, request.UserName, request.Names), ct)).ToHttp(_ => TypedResults.NoContent()))
            .RequirePermission(Permissions.Tasks.Reassign);

        // Supervisors: assign or release many tasks at once (each task's result is reported).
        tasks.MapPost("/bulk", async (BulkTaskRequest request, ICommandHandler<BulkTaskCommand, IReadOnlyList<BulkTaskResultDto>> handler, CancellationToken ct) =>
            (await handler.Handle(new BulkTaskCommand(request.Action, request.Ids ?? [], request.UserId, request.UserName, request.Names), ct)).ToHttp())
            .RequirePermission(Permissions.Tasks.Reassign);

        // Queues and their team leaders (used by the "team leader of" assignment rule).
        var queues = app.MapGroup("/api/workflow/queues").WithTags("Task queues");
        queues.MapGet("/", async (ListQuery list, IQueryHandler<ListQueuesQuery, ListPage<QueueSettingsDto>> handler, CancellationToken ct) =>
            (await handler.Handle(new ListQueuesQuery(list.Request), ct)).ToHttp())
            .RequirePermission(Permissions.Tasks.View);
        queues.MapPut("/{queue}", async (string queue, QueueLeadersRequest request, ICommandHandler<SetQueueLeadersCommand, QueueSettingsDto> handler, CancellationToken ct) =>
            (await handler.Handle(new SetQueueLeadersCommand(queue, request.Leaders ?? [], request.Name), ct)).ToHttp())
            .RequirePermission(Permissions.Tasks.Reassign);
    }

    public sealed record BulkTaskRequest(BulkTaskAction Action, IReadOnlyList<Guid>? Ids, string? UserId, string? UserName, LocalizedText? Names = null);

    public sealed record QueueLeadersRequest(IReadOnlyList<QueueLeaderDto>? Leaders, Dsp.Platform.Domain.Localization.LocalizedText? Name = null);
}
