using Dsp.Applications.Application.Applications;
using Dsp.Applications.Application.Backoffice;
using Dsp.Applications.Domain.Applications;
using Dsp.Contracts.Access;
using Dsp.Platform.Application.Messaging;
using Dsp.Platform.Web.Auth;
using Dsp.Platform.Web.Endpoints;

namespace Dsp.Applications.Api.Endpoints;

internal sealed class BackofficeEndpoints : IEndpointModule
{

    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/backoffice").WithTags("Applications (back office)");

        group.MapGet("/dashboard", async (IQueryHandler<GetDashboardQuery, DashboardDto> handler, CancellationToken ct) =>
                (await handler.Handle(new GetDashboardQuery(), ct)).ToHttp())
            .RequirePermission(Permissions.Dashboard.View);

        group.MapGet("/applications", async (Dsp.Platform.Web.Lists.ListQuery list,
                IQueryHandler<SearchApplicationsQuery, Dsp.Platform.Application.Lists.ListPage<BackofficeApplicationDto>> handler, CancellationToken ct) =>
                (await handler.Handle(new SearchApplicationsQuery(list.Request), ct)).ToHttp())
            .RequirePermission(Permissions.Applications.View);

        group.MapGet("/applications/{id:guid}", async (Guid id, IQueryHandler<GetApplicationForStaffQuery, ApplicationDetailDto> handler, CancellationToken ct) =>
                (await handler.Handle(new GetApplicationForStaffQuery(id), ct)).ToHttp())
            .RequirePermission(Permissions.Applications.View);
    }
}
