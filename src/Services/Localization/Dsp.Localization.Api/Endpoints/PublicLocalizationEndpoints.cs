using Dsp.Localization.Application;
using Dsp.Platform.Application.Messaging;
using Dsp.Platform.Web.Endpoints;

namespace Dsp.Localization.Api.Endpoints;

/// <summary>Anonymous, cacheable: the language list and i18next resources for the portal and back office.</summary>
internal sealed class PublicLocalizationEndpoints : IEndpointModule
{
    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/localization").WithTags("Localization").AllowAnonymous();

        group.MapGet("/languages", async (HttpContext http, IQueryHandler<GetPublicLanguagesQuery, LanguagesDto> handler, CancellationToken ct) =>
        {
            http.Response.Headers.CacheControl = "public, max-age=60";
            return (await handler.Handle(new GetPublicLanguagesQuery(), ct)).ToHttp();
        });

        group.MapGet("/currencies", async (HttpContext http, IQueryHandler<GetPublicCurrenciesQuery, CurrenciesDto> handler, CancellationToken ct) =>
        {
            http.Response.Headers.CacheControl = "public, max-age=60";
            return (await handler.Handle(new GetPublicCurrenciesQuery(), ct)).ToHttp();
        });

        group.MapGet("/resources/{ns}/{lang}", async (string ns, string lang, HttpContext http, IQueryHandler<GetResourceQuery, ResourceDto> handler, CancellationToken ct) =>
        {
            var result = await handler.Handle(new GetResourceQuery(ns, lang), ct);
            if (result.IsFailure)
            {
                return result.Error.ToProblem();
            }

            http.Response.Headers.ETag = result.Value.ETag;
            http.Response.Headers.CacheControl = "public, max-age=60";
            return http.Request.Headers.IfNoneMatch.Contains(result.Value.ETag)
                ? TypedResults.StatusCode(StatusCodes.Status304NotModified)
                : TypedResults.Ok(result.Value.Values);
        });
    }
}
