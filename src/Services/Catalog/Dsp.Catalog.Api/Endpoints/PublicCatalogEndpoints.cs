using Dsp.Platform.Application.Lists;
using Dsp.Platform.Web.Lists;
using Dsp.Catalog.Application.Services;
using Dsp.Platform.Application.Messaging;
using Dsp.Platform.Web.Endpoints;

namespace Dsp.Catalog.Api.Endpoints;

/// <summary>Public catalogue: browsing services needs no sign-in.</summary>
internal sealed class PublicCatalogEndpoints : IEndpointModule
{
    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/catalog").WithTags("Catalog").AllowAnonymous();

        group.MapGet("/topics", async (ListQuery list, IQueryHandler<ListTopicsQuery, ListPage<TopicDto>> handler, CancellationToken ct) =>
            (await handler.Handle(new ListTopicsQuery(list.Request), ct)).ToHttp());

        group.MapGet("/services", async (ListQuery list, IQueryHandler<ListPublicServicesQuery, ListPage<ServiceSummaryDto>> handler, CancellationToken ct) =>
            (await handler.Handle(new ListPublicServicesQuery(list.Request), ct)).ToHttp());

        group.MapGet("/services/{idOrSlug}", async (string idOrSlug, IQueryHandler<GetPublishedServiceQuery, PublishedServiceDto> handler, CancellationToken ct) =>
            (await handler.Handle(new GetPublishedServiceQuery(idOrSlug), ct)).ToHttp());
    }
}
