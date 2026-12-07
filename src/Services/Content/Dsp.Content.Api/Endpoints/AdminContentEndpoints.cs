using Dsp.Platform.Application.Lists;
using Dsp.Platform.Web.Lists;
using Dsp.Content.Application;
using Dsp.Content.Application.Media;
using Dsp.Content.Application.Slides;
using Dsp.Content.Domain.Media;
using Dsp.Contracts.Access;
using Dsp.Platform.Application.Messaging;
using Dsp.Platform.Web.Auth;
using Dsp.Platform.Web.Endpoints;
using Microsoft.AspNetCore.Mvc;

namespace Dsp.Content.Api.Endpoints;

internal sealed class AdminContentEndpoints : IEndpointModule
{
    private const long MaxUploadBytes = 210L * 1024 * 1024;

    public sealed record ReorderRequest(IReadOnlyList<Guid> Ids);

    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/content/admin").WithTags("Content administration");

        group.MapGet("/feedback", async (ListQuery list, IQueryHandler<Dsp.Content.Application.Feedback.ListFeedbackQuery, ListPage<Dsp.Content.Application.Feedback.FeedbackDto>> h, CancellationToken ct) =>
                (await h.Handle(new Dsp.Content.Application.Feedback.ListFeedbackQuery(list.Request), ct)).ToHttp())
            .RequirePermission(Permissions.Content.View);

        group.MapGet("/hero-slides", (ListQuery list, IListExecutor lists, IQueryHandler<GetAdminHeroSlidesQuery, IReadOnlyList<AdminHeroSlideDto>> h, CancellationToken ct) =>
                h.Handle(new GetAdminHeroSlidesQuery(), ct).ToListHttpAsync(ContentLists.Slides, list, lists, ct))
            .RequirePermission(Permissions.Content.View);

        group.MapPost("/hero-slides", async (HeroSlideInput input, ICommandHandler<CreateHeroSlideCommand, AdminHeroSlideDto> h, CancellationToken ct) =>
                (await h.Handle(new CreateHeroSlideCommand(input), ct)).ToHttp(s => TypedResults.Created($"/api/content/admin/hero-slides/{s.Id}", s)))
            .RequirePermission(Permissions.Content.Edit);

        group.MapPut("/hero-slides/{id:guid}", async (Guid id, HeroSlideInput input, ICommandHandler<UpdateHeroSlideCommand, AdminHeroSlideDto> h, CancellationToken ct) =>
                (await h.Handle(new UpdateHeroSlideCommand(id, input), ct)).ToHttp())
            .RequirePermission(Permissions.Content.Edit);

        group.MapDelete("/hero-slides/{id:guid}", (Guid id, ICommandHandler<HeroSlideActionCommand, Unit> h, CancellationToken ct) =>
                Act(h, id, SlideAction.Delete, ct))
            .RequirePermission(Permissions.Content.Edit);

        group.MapPost("/hero-slides/{id:guid}/activate", (Guid id, ICommandHandler<HeroSlideActionCommand, Unit> h, CancellationToken ct) =>
                Act(h, id, SlideAction.Activate, ct))
            .RequirePermission(Permissions.Content.Edit);

        group.MapPost("/hero-slides/{id:guid}/deactivate", (Guid id, ICommandHandler<HeroSlideActionCommand, Unit> h, CancellationToken ct) =>
                Act(h, id, SlideAction.Deactivate, ct))
            .RequirePermission(Permissions.Content.Edit);

        group.MapPost("/hero-slides/reorder", async (ReorderRequest request, ICommandHandler<ReorderHeroSlidesCommand, Unit> h, CancellationToken ct) =>
                (await h.Handle(new ReorderHeroSlidesCommand(request.Ids ?? []), ct)).ToHttp(_ => TypedResults.NoContent()))
            .RequirePermission(Permissions.Content.Edit);

        group.MapPost("/media", async (IFormFile file, ICommandHandler<UploadMediaCommand, MediaDto> h, CancellationToken ct) =>
            {
                await using var stream = file.OpenReadStream();
                return (await h.Handle(new UploadMediaCommand(file.FileName, file.ContentType, file.Length, stream), ct))
                    .ToHttp(m => TypedResults.Created(m.Url, m));
            })
            .RequirePermission(Permissions.Content.Edit)
            .DisableAntiforgery() // bearer-token API
            .WithMetadata(new RequestSizeLimitAttribute(MaxUploadBytes))
            .WithMetadata(new RequestFormLimitsAttribute { MultipartBodyLengthLimit = MaxUploadBytes });

        group.MapGet("/media", (ListQuery list, IListExecutor lists, IQueryHandler<ListMediaQuery, IReadOnlyList<MediaDto>> h, CancellationToken ct) =>
                h.Handle(new ListMediaQuery(null), ct).ToListHttpAsync(ContentLists.Media, list, lists, ct))
            .RequirePermission(Permissions.Content.View);

        group.MapPatch("/media/{id:guid}", async (Guid id, MediaRenameInput input, ICommandHandler<RenameMediaCommand, MediaDto> h, CancellationToken ct) =>
                (await h.Handle(new RenameMediaCommand(id, input), ct)).ToHttp())
            .RequirePermission(Permissions.Content.Edit);

        // Replace the bytes, keeping the id (slides using the file show the new one). Same kind only.
        group.MapPost("/media/{id:guid}/replace", async (Guid id, IFormFile file, ICommandHandler<ReplaceMediaCommand, MediaDto> h, CancellationToken ct) =>
            {
                await using var stream = file.OpenReadStream();
                return (await h.Handle(new ReplaceMediaCommand(id, file.FileName, file.ContentType, file.Length, stream), ct)).ToHttp();
            })
            .RequirePermission(Permissions.Content.Edit)
            .DisableAntiforgery() // bearer-token API
            .WithMetadata(new RequestSizeLimitAttribute(MaxUploadBytes))
            .WithMetadata(new RequestFormLimitsAttribute { MultipartBodyLengthLimit = MaxUploadBytes });

        group.MapDelete("/media/{id:guid}", async (Guid id, ICommandHandler<DeleteMediaCommand, Unit> h, CancellationToken ct) =>
                (await h.Handle(new DeleteMediaCommand(id), ct)).ToHttp(_ => TypedResults.NoContent()))
            .RequirePermission(Permissions.Content.Edit);
    }

    private static async Task<IResult> Act(ICommandHandler<HeroSlideActionCommand, Unit> handler, Guid id, SlideAction action, CancellationToken ct) =>
        (await handler.Handle(new HeroSlideActionCommand(id, action), ct)).ToHttp(_ => TypedResults.NoContent());
}
