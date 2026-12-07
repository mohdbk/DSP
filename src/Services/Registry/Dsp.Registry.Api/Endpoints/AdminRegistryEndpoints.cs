using Dsp.Platform.Application.Lists;
using Dsp.Platform.Web.Lists;
using Dsp.Contracts.Access;
using Dsp.Platform.Application.Messaging;
using Dsp.Platform.Domain.Localization;
using Dsp.Platform.Web.Auth;
using Dsp.Platform.Web.Endpoints;
using Dsp.Registry.Application;
using Dsp.Registry.Application.Items;
using Dsp.Registry.Application.Entities;
using Dsp.Registry.Domain.Items;
using Dsp.Registry.Domain.Entities;

namespace Dsp.Registry.Api.Endpoints;

/// <summary>Back office: entity types, entities (verification, status), records (search, status) and record types.</summary>
internal sealed class AdminRegistryEndpoints : IEndpointModule
{
    public sealed record VerifyRequest(string? Reference, string? NerId);

    public sealed record EntityTypeRequest(
        LocalizedText Name, LocalizedText? Description, IReadOnlyList<EntityIdentifierDto> Identifiers, System.Text.Json.JsonElement? ProfileSchema,
        System.Text.Json.JsonElement? ProfileUiSchema, bool RequiresVerification, IReadOnlyList<EntityRoleDto> Roles, bool IsActive,
        string? RegistrationServiceCode, string? LookupConnectorCode);

    public sealed record ConnectorRequest(
        LocalizedText Name, string UrlTemplate, IReadOnlyDictionary<string, string>? Headers, int TimeoutSeconds,
        IReadOnlyDictionary<string, string>? NamePaths, IReadOnlyDictionary<string, string>? ProfileMapping, bool IsActive);

    public sealed record ItemStatusRequest(RegistryItemStatus Status, string? Note);

    public sealed record ItemTypeRequest(LocalizedText Name, LocalizedText? Description, string NumberPrefix, int? ValidityMonths, HolderKinds Holders, bool IsActive,
        string? ParentTypeCode, int? MaxTermMonths, IReadOnlyList<int>? ReminderDays, LocalizedText? ReminderTitle, LocalizedText? ReminderBody,
        IReadOnlyList<string>? HolderEntityTypes, string? CertificateTemplateCode = null);

    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        var admin = app.MapGroup("/api/registry/admin").WithTags("Registry (back office)");

        admin.MapGet("/entity-types", async (ListQuery list, IQueryHandler<ListEntityTypesQuery, ListPage<EntityTypeDto>> h, CancellationToken ct) =>
                (await h.Handle(new ListEntityTypesQuery(list.Request), ct)).ToHttp())
            .RequirePermission(Permissions.Registry.View);

        admin.MapPut("/entity-types/{code}", async (string code, EntityTypeRequest r, ICommandHandler<UpsertEntityTypeCommand, EntityTypeDto> h, CancellationToken ct) =>
                (await h.Handle(new UpsertEntityTypeCommand(code, r.Name, r.Description, r.Identifiers, r.ProfileSchema, r.ProfileUiSchema, r.RequiresVerification, r.Roles, r.IsActive, r.RegistrationServiceCode, r.LookupConnectorCode), ct)).ToHttp())
            .RequirePermission(Permissions.Registry.ManageTypes);

        admin.MapGet("/connectors", async (ListQuery list, IQueryHandler<ListLookupConnectorsQuery, ListPage<LookupConnectorDto>> h, CancellationToken ct) =>
                (await h.Handle(new ListLookupConnectorsQuery(list.Request), ct)).ToHttp())
            .RequirePermission(Permissions.Registry.View);

        admin.MapPut("/connectors/{code}", async (string code, ConnectorRequest r, ICommandHandler<UpsertLookupConnectorCommand, LookupConnectorDto> h, CancellationToken ct) =>
                (await h.Handle(new UpsertLookupConnectorCommand(code, r.Name, r.UrlTemplate, r.Headers, r.TimeoutSeconds, r.NamePaths, r.ProfileMapping, r.IsActive), ct)).ToHttp())
            .RequirePermission(Permissions.Registry.ManageTypes);

        admin.MapGet("/entities", async (ListQuery list, IQueryHandler<SearchEntitiesQuery, ListPage<EntitySummaryDto>> h, CancellationToken ct) =>
                (await h.Handle(new SearchEntitiesQuery(list.Request), ct)).ToHttp())
            .RequirePermission(Permissions.Registry.View);

        admin.MapGet("/entities/{id:guid}", async (Guid id, IQueryHandler<GetEntityQuery, EntityDto> h, CancellationToken ct) =>
                (await h.Handle(new GetEntityQuery(id), ct)).ToHttp())
            .RequirePermission(Permissions.Registry.View);

        admin.MapPost("/entities/{id:guid}/verify", async (Guid id, VerifyRequest r, ICommandHandler<EntityActionCommand, EntityDto> h, CancellationToken ct) =>
                (await h.Handle(new EntityActionCommand(id, EntityAction.Verify, r.Reference ?? r.NerId), ct)).ToHttp())
            .RequirePermission(Permissions.Registry.Manage);

        foreach (var (route, action) in new[] { ("suspend", EntityAction.Suspend), ("reactivate", EntityAction.Reactivate), ("close", EntityAction.Close) })
        {
            admin.MapPost($"/entities/{{id:guid}}/{route}", async (Guid id, ICommandHandler<EntityActionCommand, EntityDto> h, CancellationToken ct) =>
                    (await h.Handle(new EntityActionCommand(id, action, null), ct)).ToHttp())
                .RequirePermission(Permissions.Registry.Manage);
        }

        admin.MapGet("/items", async (ListQuery list, IQueryHandler<SearchItemsQuery, ListPage<RegistryItemSummaryDto>> h, CancellationToken ct) =>
                (await h.Handle(new SearchItemsQuery(list.Request), ct)).ToHttp())
            .RequirePermission(Permissions.Registry.View);

        admin.MapGet("/items/{id:guid}", async (Guid id, IQueryHandler<GetItemQuery, RegistryItemDto> h, CancellationToken ct) =>
                (await h.Handle(new GetItemQuery(id), ct)).ToHttp())
            .RequirePermission(Permissions.Registry.View);

        admin.MapPost("/items/{id:guid}/status", async (Guid id, ItemStatusRequest r, ICommandHandler<ChangeItemStatusCommand, RegistryItemDto> h, CancellationToken ct) =>
                (await h.Handle(new ChangeItemStatusCommand(id, r.Status, r.Note), ct)).ToHttp())
            .RequirePermission(Permissions.Registry.Manage);

        admin.MapGet("/item-types", async (ListQuery list, IQueryHandler<ListItemTypesQuery, ListPage<RegistryItemTypeDto>> h, CancellationToken ct) =>
                (await h.Handle(new ListItemTypesQuery(list.Request), ct)).ToHttp())
            .RequirePermission(Permissions.Registry.View);

        admin.MapPut("/item-types/{code}", async (string code, ItemTypeRequest r, ICommandHandler<UpsertItemTypeCommand, RegistryItemTypeDto> h, CancellationToken ct) =>
                (await h.Handle(new UpsertItemTypeCommand(code, r.Name, r.Description, r.NumberPrefix, r.ValidityMonths, r.Holders, r.IsActive, r.ParentTypeCode, r.MaxTermMonths, r.ReminderDays, r.ReminderTitle, r.ReminderBody, r.HolderEntityTypes, r.CertificateTemplateCode), ct)).ToHttp())
            .RequirePermission(Permissions.Registry.ManageTypes);
    }
}
