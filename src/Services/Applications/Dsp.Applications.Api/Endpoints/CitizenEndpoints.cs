using System.Text.Json;
using Dsp.Applications.Application.Applications;
using Dsp.Platform.Application.Messaging;
using Dsp.Platform.Web.Auth;
using Dsp.Platform.Web.Endpoints;

namespace Dsp.Applications.Api.Endpoints;

internal sealed class CitizenEndpoints : IEndpointModule
{
    public sealed record SubmitRequest(Guid ServiceId, JsonElement Data, Guid? OrganizationId, Guid? RegistryItemId);

    public sealed record DataRequest(JsonElement Data);

    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/applications").WithTags("Applications (citizen)").RequireAuthorization(DspPolicies.Citizen);

        group.MapPost("/", async (SubmitRequest request, ICommandHandler<SubmitApplicationCommand, SubmitApplicationResult> handler, CancellationToken ct) =>
            (await handler.Handle(new SubmitApplicationCommand(request.ServiceId, request.Data, request.OrganizationId, request.RegistryItemId), ct))
                .ToHttp(r => TypedResults.Created($"/api/applications/{r.Id}", r)));

        group.MapGet("/mine", async (Dsp.Platform.Web.Lists.ListQuery list, IQueryHandler<GetMyApplicationsQuery, Dsp.Platform.Application.Lists.ListPage<ApplicationSummaryDto>> handler, CancellationToken ct) =>
            (await handler.Handle(new GetMyApplicationsQuery(list.Request), ct)).ToHttp());

        // Drafts: saved while the citizen fills the form in; deleted automatically when the application is submitted.
        group.MapGet("/drafts", async (Dsp.Platform.Web.Lists.ListQuery list, IQueryHandler<ListMyDraftsQuery, Dsp.Platform.Application.Lists.ListPage<DraftSummaryDto>> handler, CancellationToken ct) =>
            (await handler.Handle(new ListMyDraftsQuery(list.Request), ct)).ToHttp());
        group.MapGet("/drafts/{serviceId:guid}", async (Guid serviceId, IQueryHandler<GetMyDraftQuery, DraftDto> handler, CancellationToken ct) =>
            (await handler.Handle(new GetMyDraftQuery(serviceId), ct)).ToHttp());
        group.MapPut("/drafts/{serviceId:guid}", async (Guid serviceId, DraftRequest request, ICommandHandler<SaveMyDraftCommand, DraftDto> handler, CancellationToken ct) =>
            (await handler.Handle(new SaveMyDraftCommand(serviceId, request.Data, request.OnBehalfOfEntityId), ct)).ToHttp());
        group.MapDelete("/drafts/{serviceId:guid}", async (Guid serviceId, ICommandHandler<DeleteMyDraftCommand, Unit> handler, CancellationToken ct) =>
            (await handler.Handle(new DeleteMyDraftCommand(serviceId), ct)).ToHttp(_ => TypedResults.NoContent()));

        group.MapGet("/{id:guid}", async (Guid id, IQueryHandler<GetMyApplicationQuery, ApplicationDetailDto> handler, CancellationToken ct) =>
            (await handler.Handle(new GetMyApplicationQuery(id), ct)).ToHttp());

        group.MapPut("/{id:guid}/data", async (Guid id, DataRequest request, ICommandHandler<ResubmitApplicationCommand, Unit> handler, CancellationToken ct) =>
            (await handler.Handle(new ResubmitApplicationCommand(id, request.Data), ct)).ToHttp(_ => TypedResults.NoContent()));

        group.MapPost("/{id:guid}/cancel", async (Guid id, ICommandHandler<CancelApplicationCommand, Unit> handler, CancellationToken ct) =>
            (await handler.Handle(new CancelApplicationCommand(id), ct)).ToHttp(_ => TypedResults.NoContent()));
    }

    public sealed record DraftRequest(System.Text.Json.JsonElement Data, Guid? OnBehalfOfEntityId);
}
