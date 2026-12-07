using Dsp.Platform.Application.Lists;
using Dsp.Platform.Web.Lists;
using System.Text.Json;
using Dsp.Catalog.Application.Services;
using Dsp.Catalog.Application.Topics;
using Dsp.Catalog.Application.Workflows;
using Dsp.Contracts.Access;
using Dsp.Platform.Application.Messaging;
using Dsp.Platform.Domain.Localization;
using Dsp.Platform.Web.Auth;
using Dsp.Platform.Web.Endpoints;

namespace Dsp.Catalog.Api.Endpoints;

internal sealed class AdminCatalogEndpoints : IEndpointModule
{
    public sealed record DocumentRequest(JsonElement Document);

    public sealed record TopicRequest(string Slug, LocalizedText Name, string? Icon, int Order);

    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/catalog/admin").WithTags("Catalog administration");

        group.MapGet("/services", async (ListQuery list, IQueryHandler<ListAdminServicesQuery, ListPage<AdminServiceSummaryDto>> h, CancellationToken ct) =>
                (await h.Handle(new ListAdminServicesQuery(list.Request), ct)).ToHttp())
            .RequirePermission(Permissions.Catalog.View);

        group.MapPost("/services", async (DocumentRequest request, ICommandHandler<CreateServiceCommand, AdminServiceDto> h, CancellationToken ct) =>
                (await h.Handle(new CreateServiceCommand(request.Document), ct)).ToHttp(s => TypedResults.Created($"/api/catalog/admin/services/{s.Id}", s)))
            .RequirePermission(Permissions.Catalog.Edit);

        group.MapGet("/services/{id:guid}", async (Guid id, IQueryHandler<GetAdminServiceQuery, AdminServiceDto> h, CancellationToken ct) =>
                (await h.Handle(new GetAdminServiceQuery(id), ct)).ToHttp())
            .RequirePermission(Permissions.Catalog.View);

        group.MapPut("/services/{id:guid}/draft", async (Guid id, DocumentRequest request, ICommandHandler<SaveDraftCommand, AdminServiceDto> h, CancellationToken ct) =>
                (await h.Handle(new SaveDraftCommand(id, request.Document), ct)).ToHttp())
            .RequirePermission(Permissions.Catalog.Edit);

        group.MapDelete("/services/{id:guid}/draft", (Guid id, ICommandHandler<ServiceActionCommand, AdminServiceDto> h, CancellationToken ct) =>
                Act(h, id, ServiceAction.DiscardDraft, ct))
            .RequirePermission(Permissions.Catalog.Edit);

        group.MapPost("/services/{id:guid}/draft/publish", async (Guid id, ICommandHandler<ServiceActionCommand, AdminServiceDto> h, CancellationToken ct) =>
                (await h.Handle(new ServiceActionCommand(id, ServiceAction.Publish), ct)).ToHttp())
            .RequirePermission(Permissions.Catalog.Publish);

        group.MapPost("/services/{id:guid}/activate", (Guid id, ICommandHandler<ServiceActionCommand, AdminServiceDto> h, CancellationToken ct) =>
                Act(h, id, ServiceAction.Activate, ct))
            .RequirePermission(Permissions.Catalog.Publish);

        group.MapPost("/services/{id:guid}/deactivate", (Guid id, ICommandHandler<ServiceActionCommand, AdminServiceDto> h, CancellationToken ct) =>
                Act(h, id, ServiceAction.Deactivate, ct))
            .RequirePermission(Permissions.Catalog.Publish);

        group.MapGet("/services/{id:guid}/versions/{version:int}", async (Guid id, int version, IQueryHandler<GetServiceVersionQuery, ServiceVersionDto> h, CancellationToken ct) =>
                (await h.Handle(new GetServiceVersionQuery(id, version), ct)).ToHttp())
            .RequirePermission(Permissions.Catalog.View);

        group.MapGet("/workflows", async (ListQuery list, IQueryHandler<ListWorkflowOptionsQuery, ListPage<WorkflowOptionDto>> h, CancellationToken ct) =>
                (await h.Handle(new ListWorkflowOptionsQuery(list.Request), ct)).ToHttp())
            .RequirePermission(Permissions.Catalog.View);

        group.MapGet("/topics", async (ListQuery list, IQueryHandler<ListTopicsQuery, ListPage<TopicDto>> h, CancellationToken ct) =>
                (await h.Handle(new ListTopicsQuery(list.Request), ct)).ToHttp())
            .RequirePermission(Permissions.Catalog.View);

        // Search synonyms ("trademark" ↔ "trade mark"), used by the public catalogue search.
        group.MapGet("/synonyms", async (ListQuery list, IQueryHandler<ListSynonymsQuery, ListPage<SynonymDto>> h, CancellationToken ct) =>
                (await h.Handle(new ListSynonymsQuery(list.Request), ct)).ToHttp())
            .RequirePermission(Permissions.Catalog.View);
        group.MapPut("/synonyms/{term}", async (string term, SynonymRequest r, ICommandHandler<SaveSynonymCommand, SynonymDto> h, CancellationToken ct) =>
                (await h.Handle(new SaveSynonymCommand(term, r.Alternatives ?? []), ct)).ToHttp())
            .RequirePermission(Permissions.Catalog.Edit);
        group.MapDelete("/synonyms/{term}", async (string term, ICommandHandler<DeleteSynonymCommand, Unit> h, CancellationToken ct) =>
                (await h.Handle(new DeleteSynonymCommand(term), ct)).ToHttp(_ => TypedResults.NoContent()))
            .RequirePermission(Permissions.Catalog.Edit);

        group.MapPost("/topics", async (TopicRequest r, ICommandHandler<UpsertTopicCommand, TopicDto> h, CancellationToken ct) =>
                (await h.Handle(new UpsertTopicCommand(r.Slug, r.Name, r.Icon, r.Order), ct)).ToHttp(t => TypedResults.Created($"/api/catalog/topics", t)))
            .RequirePermission(Permissions.Catalog.Edit);

        group.MapPut("/topics/{slug}", async (string slug, TopicRequest r, ICommandHandler<UpsertTopicCommand, TopicDto> h, CancellationToken ct) =>
                (await h.Handle(new UpsertTopicCommand(slug, r.Name, r.Icon, r.Order), ct)).ToHttp())
            .RequirePermission(Permissions.Catalog.Edit);
    }

    private static async Task<IResult> Act(ICommandHandler<ServiceActionCommand, AdminServiceDto> handler, Guid id, ServiceAction action, CancellationToken ct) =>
        (await handler.Handle(new ServiceActionCommand(id, action), ct)).ToHttp(_ => TypedResults.NoContent());

    public sealed record SynonymRequest(IReadOnlyList<string>? Alternatives);
}
