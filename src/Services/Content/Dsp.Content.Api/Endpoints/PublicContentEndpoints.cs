using Dsp.Platform.Application.Lists;
using Dsp.Platform.Web.Lists;
using Dsp.Content.Application;
using Dsp.Content.Application.Media;
using Dsp.Content.Application.Slides;
using Dsp.Platform.Application.Messaging;
using Dsp.Platform.Web.Endpoints;
using Microsoft.Net.Http.Headers;

namespace Dsp.Content.Api.Endpoints;

/// <summary>Public portal content: hero slides and media streaming (no sign-in).</summary>
internal sealed class PublicContentEndpoints : IEndpointModule
{
    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/content").WithTags("Content").AllowAnonymous();

        group.MapGet("/hero-slides", (HttpContext http, ListQuery list, IListExecutor lists, IQueryHandler<GetPublicHeroSlidesQuery, IReadOnlyList<HeroSlideDto>> handler, CancellationToken ct) =>
        {
            http.Response.Headers.CacheControl = "public, max-age=60";
            return handler.Handle(new GetPublicHeroSlidesQuery(), ct).ToListHttpAsync(ContentLists.PublicSlides, list, lists, ct);
        });

        // "Was this page helpful?" (Customer Pulse). Rate-limited at the gateway.
        group.MapPost("/feedback", async (Dsp.Content.Application.Feedback.SubmitFeedbackCommand command,
                ICommandHandler<Dsp.Content.Application.Feedback.SubmitFeedbackCommand, Unit> handler, CancellationToken ct) =>
            (await handler.Handle(command, ct)).ToHttp(_ => TypedResults.NoContent()));

        group.MapGet("/media/{id:guid}", async (Guid id, HttpContext http, IQueryHandler<GetMediaContentQuery, MediaContent> handler, CancellationToken ct) =>
        {
            var request = http.Request.Headers;
            var result = await handler.Handle(new GetMediaContentQuery(id, request.Range.ToString(), request.IfNoneMatch.ToString()), ct);
            var response = http.Response;

            if (result.IsFailure)
            {
                if (result.Error.Code == "Content.RangeNotSatisfiable")
                {
                    response.Headers.ContentRange = result.Error.Description;
                    return Results.StatusCode(StatusCodes.Status416RangeNotSatisfiable);
                }

                return result.Error.ToProblem();
            }

            var media = result.Value;
            response.Headers.AcceptRanges = "bytes";
            response.Headers.ETag = media.ETag;
            response.Headers.CacheControl = "public, max-age=31536000, immutable"; // content-addressed by id
            if (media.NotModified)
            {
                return Results.StatusCode(StatusCodes.Status304NotModified);
            }

            response.ContentType = media.ContentType;
            if (media.Range is { } range)
            {
                response.StatusCode = StatusCodes.Status206PartialContent;
                response.Headers.ContentRange = new ContentRangeHeaderValue(range.From, range.To, media.TotalSize).ToString();
                response.ContentLength = range.Length;
            }
            else
            {
                response.ContentLength = media.TotalSize;
            }

            await using (media.Content)
            {
                await media.Content!.CopyToAsync(response.Body, 81920, ct);
            }

            return Results.Empty;
        });
    }
}
