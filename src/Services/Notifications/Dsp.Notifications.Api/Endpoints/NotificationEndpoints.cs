using Dsp.Platform.Application.Lists;
using Dsp.Platform.Web.Lists;
using Dsp.Notifications.Application.Notifications;
using Dsp.Platform.Application.Messaging;
using Dsp.Platform.Web.Auth;
using Dsp.Platform.Web.Endpoints;

namespace Dsp.Notifications.Api.Endpoints;

internal sealed class NotificationEndpoints : IEndpointModule
{
    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/notifications").WithTags("Notifications").RequireAuthorization(DspPolicies.Citizen);

        group.MapGet("/mine", async (ListQuery list, IQueryHandler<GetMyNotificationsQuery, ListPage<NotificationDto>> handler, CancellationToken ct) =>
            (await handler.Handle(new GetMyNotificationsQuery(list.Request), ct)).ToHttp());

        group.MapPost("/{id:guid}/read", async (Guid id, ICommandHandler<MarkReadCommand, Unit> handler, CancellationToken ct) =>
            (await handler.Handle(new MarkReadCommand(id), ct)).ToHttp(_ => TypedResults.NoContent()));

        group.MapPost("/read-all", async (ICommandHandler<MarkReadCommand, Unit> handler, CancellationToken ct) =>
            (await handler.Handle(new MarkReadCommand(null), ct)).ToHttp(_ => TypedResults.NoContent()));
    }
}
