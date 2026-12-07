using Dsp.Platform.Application.Lists;
using Dsp.Platform.Web.Lists;
using Dsp.Contracts.Access;
using Dsp.Platform.Application.Messaging;
using Dsp.Platform.Domain.Localization;
using Dsp.Platform.Web.Auth;
using Dsp.Platform.Web.Endpoints;
using Dsp.Reference.Application.Lists;

namespace Dsp.Reference.Api.Endpoints;

/// <summary>Reference lists: public reads for forms, and the back-office editor.</summary>
internal sealed class ReferenceEndpoints : IEndpointModule
{
    public sealed record ListRequest(LocalizedText Name, LocalizedText? Description, string? ParentListCode);

    public sealed record ItemRequest(LocalizedText Labels, int Order, string? ParentCode, IReadOnlyDictionary<string, string>? ExternalCodes);

    public sealed record ActiveRequest(bool Active);

    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        var pub = app.MapGroup("/api/reference/lists").WithTags("Reference lists").AllowAnonymous();

        pub.MapGet("/", (ListQuery list, IListExecutor lists, IQueryHandler<ListPublicListsQuery, IReadOnlyList<ListSummaryDto>> h, CancellationToken ct) =>
            h.Handle(new ListPublicListsQuery(), ct).ToListHttpAsync(ReferenceLists.Lists, list, lists, ct));

        // A list's items as a paged list (pickers search here): active items, in the list's order.
        pub.MapGet("/{code}/items", async (string code, ListQuery list, IListExecutor lists, IQueryHandler<GetPublicListQuery, PublicListDto> h, CancellationToken ct) =>
        {
            var found = await h.Handle(new GetPublicListQuery(code, null), ct);
            return found.IsFailure ? found.ToHttp() : (await lists.ExecuteAsync(found.Value.Items.AsQueryable(), ReferenceLists.PublicItems, list.Request, ct)).ToHttp();
        });

        // Active items (optionally under one parent item); cacheable for a short while.
        pub.MapGet("/{code}", async (string code, string? parent, HttpContext http, IQueryHandler<GetPublicListQuery, PublicListDto> h, CancellationToken ct) =>
        {
            http.Response.Headers.CacheControl = "public, max-age=60";
            return (await h.Handle(new GetPublicListQuery(code, parent), ct)).ToHttp();
        });

        var admin = app.MapGroup("/api/reference/admin/lists").WithTags("Reference lists (back office)");

        admin.MapGet("/", (ListQuery list, IListExecutor lists, IQueryHandler<ListAllListsQuery, IReadOnlyList<ListSummaryDto>> h, CancellationToken ct) =>
                h.Handle(new ListAllListsQuery(), ct).ToListHttpAsync(ReferenceLists.Lists, list, lists, ct))
            .RequirePermission(Permissions.Reference.Manage);

        admin.MapGet("/{code}", async (string code, IQueryHandler<GetListQuery, ListDto> h, CancellationToken ct) =>
                (await h.Handle(new GetListQuery(code), ct)).ToHttp())
            .RequirePermission(Permissions.Reference.Manage);

        admin.MapGet("/{code}/items", async (string code, ListQuery list, IListExecutor lists, IQueryHandler<GetListQuery, ListDto> h, CancellationToken ct) =>
            {
                var found = await h.Handle(new GetListQuery(code), ct);
                return found.IsFailure ? found.ToHttp() : (await lists.ExecuteAsync(found.Value.Items.AsQueryable(), ReferenceLists.Items, list.Request, ct)).ToHttp();
            })
            .RequirePermission(Permissions.Reference.Manage);

        admin.MapPut("/{code}", async (string code, ListRequest r, ICommandHandler<UpsertListCommand, ListDto> h, CancellationToken ct) =>
                (await h.Handle(new UpsertListCommand(code, r.Name, r.Description, r.ParentListCode), ct)).ToHttp())
            .RequirePermission(Permissions.Reference.Manage);

        admin.MapPut("/{code}/items/{item}", async (string code, string item, ItemRequest r, ICommandHandler<UpsertItemCommand, ListDto> h, CancellationToken ct) =>
                (await h.Handle(new UpsertItemCommand(code, item, r.Labels, r.Order, r.ParentCode, r.ExternalCodes), ct)).ToHttp())
            .RequirePermission(Permissions.Reference.Manage);

        admin.MapPost("/{code}/items/{item}/active", async (string code, string item, ActiveRequest r, ICommandHandler<SetItemActiveCommand, ListDto> h, CancellationToken ct) =>
                (await h.Handle(new SetItemActiveCommand(code, item, r.Active), ct)).ToHttp())
            .RequirePermission(Permissions.Reference.Manage);

        // For data migrations: which item an external system's code maps to.
        admin.MapGet("/{code}/map", async (string code, string system, string value, IQueryHandler<MapExternalCodeQuery, ItemDto> h, CancellationToken ct) =>
                (await h.Handle(new MapExternalCodeQuery(code, system, value), ct)).ToHttp())
            .RequirePermission(Permissions.Reference.Manage);
    }
}
