using System.Text.Json;
using Dsp.Contracts.Access;
using Dsp.Platform.Application.Messaging;
using Dsp.Platform.Web.Auth;
using Dsp.Platform.Web.Endpoints;
using Dsp.Workflow.Application.Processes;
using Dsp.Workflow.Domain.Processes;

namespace Dsp.Workflow.Api.Endpoints;

/// <summary>Service Studio processes: design (drafts), validation, publishing to the engine and version history.</summary>
internal sealed class ProcessEndpoints : IEndpointModule
{
    public sealed record ProcessRequest(JsonElement Definition);

    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/workflow/processes").WithTags("Service Studio processes");

        group.MapGet("/", async (Dsp.Platform.Web.Lists.ListQuery list, IQueryHandler<ListProcessesQuery, Dsp.Platform.Application.Lists.ListPage<ProcessSummaryDto>> h, CancellationToken ct) =>
                (await h.Handle(new ListProcessesQuery(list.Request), ct)).ToHttp())
            .RequirePermission(Permissions.Workflows.View);

        group.MapGet("/usages", async (Dsp.Platform.Web.Lists.ListQuery list, IQueryHandler<ListProcessUsagesQuery, Dsp.Platform.Application.Lists.ListPage<ProcessUsageDto>> h, CancellationToken ct) =>
                (await h.Handle(new ListProcessUsagesQuery(list.Request), ct)).ToHttp())
            .RequirePermission(Permissions.Workflows.View);

        group.MapGet("/designer-metadata", async (IQueryHandler<GetProcessDesignerMetadataQuery, ProcessDesignerMetadataDto> h, CancellationToken ct) =>
                (await h.Handle(new GetProcessDesignerMetadataQuery(), ct)).ToHttp())
            .RequirePermission(Permissions.Workflows.View);

        group.MapPost("/validate", async (ProcessRequest request, IQueryHandler<ValidateProcessQuery, ProcessValidationResult> h, CancellationToken ct) =>
                (await h.Handle(new ValidateProcessQuery(request.Definition), ct)).ToHttp())
            .RequirePermission(Permissions.Workflows.Design);

        group.MapPost("/", async (ProcessRequest request, ICommandHandler<CreateProcessCommand, ProcessDto> h, CancellationToken ct) =>
                (await h.Handle(new CreateProcessCommand(request.Definition), ct))
                    .ToHttp(p => TypedResults.Created($"/api/workflow/processes/{p.Summary.Id}", p)))
            .RequirePermission(Permissions.Workflows.Design);

        group.MapGet("/{id}", async (string id, IQueryHandler<GetProcessQuery, ProcessDto> h, CancellationToken ct) =>
                (await h.Handle(new GetProcessQuery(id), ct)).ToHttp())
            .RequirePermission(Permissions.Workflows.View);

        group.MapPut("/{id}/draft", async (string id, ProcessRequest request, ICommandHandler<SaveProcessDraftCommand, ProcessDto> h, CancellationToken ct) =>
                (await h.Handle(new SaveProcessDraftCommand(id, request.Definition), ct)).ToHttp())
            .RequirePermission(Permissions.Workflows.Design);

        group.MapDelete("/{id}/draft", (string id, ICommandHandler<ProcessActionCommand, ProcessDto> h, CancellationToken ct) =>
                Act(h, id, ProcessAction.DiscardDraft, ct))
            .RequirePermission(Permissions.Workflows.Design);

        group.MapPost("/{id}/draft/publish", (string id, ICommandHandler<ProcessActionCommand, ProcessDto> h, CancellationToken ct) =>
                Act(h, id, ProcessAction.Publish, ct))
            .RequirePermission(Permissions.Workflows.Publish);

        group.MapPost("/{id}/activate", (string id, ICommandHandler<ProcessActionCommand, ProcessDto> h, CancellationToken ct) =>
                Act(h, id, ProcessAction.Activate, ct))
            .RequirePermission(Permissions.Workflows.Publish);

        group.MapPost("/{id}/deactivate", (string id, ICommandHandler<ProcessActionCommand, ProcessDto> h, CancellationToken ct) =>
                Act(h, id, ProcessAction.Deactivate, ct))
            .RequirePermission(Permissions.Workflows.Publish);

        group.MapGet("/{id}/versions/{version:int}", async (string id, int version, IQueryHandler<GetProcessVersionQuery, ProcessVersionDto> h, CancellationToken ct) =>
                (await h.Handle(new GetProcessVersionQuery(id, version), ct)).ToHttp())
            .RequirePermission(Permissions.Workflows.View);

        group.MapPost("/{id}/versions/{version:int}/restore", async (string id, int version, ICommandHandler<RestoreProcessVersionCommand, ProcessDto> h, CancellationToken ct) =>
                (await h.Handle(new RestoreProcessVersionCommand(id, version), ct)).ToHttp())
            .RequirePermission(Permissions.Workflows.Design);
    }

    private static async Task<IResult> Act(ICommandHandler<ProcessActionCommand, ProcessDto> handler, string id, ProcessAction action, CancellationToken ct) =>
        (await handler.Handle(new ProcessActionCommand(id, action), ct)).ToHttp();
}
