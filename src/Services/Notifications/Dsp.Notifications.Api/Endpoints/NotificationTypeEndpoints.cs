using Dsp.Platform.Application.Lists;
using Dsp.Platform.Web.Lists;
using Dsp.Notifications.Application.Notifications;
using Dsp.Contracts.Access;
using Dsp.Notifications.Application.Notifications;
using Dsp.Notifications.Domain.Notifications;
using Dsp.Platform.Application.Messaging;
using Dsp.Platform.Web.Auth;
using Dsp.Platform.Web.Endpoints;

namespace Dsp.Notifications.Api.Endpoints;

internal sealed class NotificationTypeEndpoints : IEndpointModule
{
    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        // Public: the frontends use it for icons, tones and names of notifications.
        app.MapGet("/api/notifications/types", async (HttpContext http, ListQuery list, IListExecutor lists, IQueryHandler<ListNotificationTypesQuery, IReadOnlyList<NotificationTypeAdminDto>> handler, CancellationToken ct) =>
            {
                http.Response.Headers.CacheControl = "public, max-age=60";
                var types = await handler.Handle(new ListNotificationTypesQuery(IncludeInactive: false), ct);
                return types.IsFailure
                    ? types.ToHttp()
                    : (await lists.ExecuteAsync(types.Value.Select(t => new NotificationTypeDto(t.Code, t.Name, t.Description, t.Icon, t.Tone, t.IsActive)).ToList().AsQueryable(),
                        NotificationLists.PublicTypes, list.Request, ct)).ToHttp();
            })
            .WithTags("Notification types")
            .AllowAnonymous();

        var admin = app.MapGroup("/api/notifications/admin/types").WithTags("Notification types (admin)").RequirePermission(Permissions.Notifications.Manage);

        admin.MapGet("/", (ListQuery list, IListExecutor lists, IQueryHandler<ListNotificationTypesQuery, IReadOnlyList<NotificationTypeAdminDto>> handler, CancellationToken ct) =>
            handler.Handle(new ListNotificationTypesQuery(IncludeInactive: true), ct).ToListHttpAsync(NotificationLists.Types, list, lists, ct));

        admin.MapGet("/icons", async (ListQuery list, IListExecutor lists, CancellationToken ct) =>
            (await lists.ExecuteAsync(NotificationType.Icons.AsQueryable(), NotificationLists.Icons, list.Request, ct)).ToHttp());

        admin.MapPost("/", async (NotificationTypeInput input, ICommandHandler<CreateNotificationTypeCommand, NotificationTypeAdminDto> handler, CancellationToken ct) =>
            (await handler.Handle(new CreateNotificationTypeCommand(input), ct)).ToHttp(t => TypedResults.Created($"/api/notifications/admin/types/{t.Code}", t)));

        admin.MapPut("/{code}", async (string code, NotificationTypeInput input, ICommandHandler<UpdateNotificationTypeCommand, NotificationTypeAdminDto> handler, CancellationToken ct) =>
            (await handler.Handle(new UpdateNotificationTypeCommand(code, input), ct)).ToHttp());

        admin.MapDelete("/{code}", (string code, ICommandHandler<NotificationTypeActionCommand, Unit> handler, CancellationToken ct) =>
            Act(handler, code, NotificationTypeAction.Delete, ct));

        admin.MapPost("/{code}/activate", (string code, ICommandHandler<NotificationTypeActionCommand, Unit> handler, CancellationToken ct) =>
            Act(handler, code, NotificationTypeAction.Activate, ct));

        admin.MapPost("/{code}/deactivate", (string code, ICommandHandler<NotificationTypeActionCommand, Unit> handler, CancellationToken ct) =>
            Act(handler, code, NotificationTypeAction.Deactivate, ct));
    }

    private static async Task<IResult> Act(ICommandHandler<NotificationTypeActionCommand, Unit> handler, string code, NotificationTypeAction action, CancellationToken ct) =>
        (await handler.Handle(new NotificationTypeActionCommand(code, action), ct)).ToHttp(_ => TypedResults.NoContent());
}
