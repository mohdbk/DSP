using System.Text.Json;
using Dsp.Platform.Application.Messaging;
using Dsp.Platform.Domain.Localization;
using Dsp.Platform.Web.Auth;
using Dsp.Platform.Web.Endpoints;
using Dsp.Registry.Application;
using Dsp.Registry.Application.Entities;
using Dsp.Registry.Application.Items;

namespace Dsp.Registry.Api.Endpoints;

/// <summary>The signed-in citizen's entities (organisations, establishments, …), representatives and records.</summary>
internal sealed class CitizenRegistryEndpoints : IEndpointModule
{
    public sealed record EntityRequest(string TypeCode, IReadOnlyDictionary<string, string>? Identifiers, LocalizedText Name, JsonElement? Profile);

    public sealed record ProfileRequest(LocalizedText Name, JsonElement? Profile);

    public sealed record RegistrationCheckRequest(string ServiceCode, JsonElement Data);

    public sealed record LookupRequest(IReadOnlyDictionary<string, string>? Identifiers);

    public sealed record RepresentativeRequest(string EmiratesId, LocalizedText Name, string RoleCode, bool CanManageOthers, IReadOnlyList<string>? AllowedCategories, DateTimeOffset? ValidUntil);

    public sealed record TransferRequest(string EmiratesId, LocalizedText? Name, string? PreviousOwnerRole);

    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        // Public: what the verify page asks with the code a holder shared. Rate-limited at the gateway.
        app.MapGet("/api/registry/verify/{code}", async (string code, IQueryHandler<VerifyRecordQuery, RecordVerificationDto> h, CancellationToken ct) =>
                (await h.Handle(new VerifyRecordQuery(code), ct)).ToHttp())
            .WithTags("Registry (public)")
            .AllowAnonymous();

        var me = app.MapGroup("/api/registry/me").WithTags("Registry (citizen)").RequireAuthorization(DspPolicies.Citizen);

        // What a citizen can register (active entity types with their identifier fields, profile form and roles).
        me.MapGet("/entity-types", (Dsp.Platform.Web.Lists.ListQuery list, Dsp.Platform.Application.Lists.IListExecutor lists,
                IQueryHandler<GetRegistrableEntityTypesQuery, IReadOnlyList<EntityTypeDto>> h, CancellationToken ct) =>
            Dsp.Platform.Web.Lists.ListResults.ToListHttpAsync(h.Handle(new GetRegistrableEntityTypesQuery(), ct), EntityLists.Types, list, lists, ct));

        // Pre-fills the registration form from the external system the type is connected to (e.g. the licensing system).
        me.MapPost("/entity-types/{code}/lookup", async (string code, LookupRequest r, IQueryHandler<LookupEntityQuery, EntityLookupDto> h, CancellationToken ct) =>
            (await h.Handle(new LookupEntityQuery(code, r.Identifiers), ct)).ToHttp());

        me.MapGet("/entities", async (Dsp.Platform.Web.Lists.ListQuery list, IQueryHandler<GetMyEntitiesQuery, Dsp.Platform.Application.Lists.ListPage<EntitySummaryDto>> h, CancellationToken ct) =>
            (await h.Handle(new GetMyEntitiesQuery(list.Request), ct)).ToHttp());

        me.MapPost("/entities", async (EntityRequest r, ICommandHandler<RegisterEntityCommand, EntityDto> h, CancellationToken ct) =>
            (await h.Handle(new RegisterEntityCommand(r.TypeCode, r.Identifiers, r.Name, r.Profile), ct))
                .ToHttp(e => TypedResults.Created($"/api/registry/me/entities/{e.Id}", e)));

        me.MapGet("/entities/{id:guid}", async (Guid id, IQueryHandler<GetMyEntityQuery, EntityDto> h, CancellationToken ct) =>
            (await h.Handle(new GetMyEntityQuery(id), ct)).ToHttp());

        me.MapPut("/entities/{id:guid}/profile", async (Guid id, ProfileRequest r, ICommandHandler<UpdateEntityProfileCommand, EntityDto> h, CancellationToken ct) =>
            (await h.Handle(new UpdateEntityProfileCommand(id, r.Name, r.Profile), ct)).ToHttp());

        me.MapPost("/entities/{id:guid}/representatives", async (Guid id, RepresentativeRequest r, ICommandHandler<AddRepresentativeCommand, EntityDto> h, CancellationToken ct) =>
            (await h.Handle(new AddRepresentativeCommand(id, r.EmiratesId, r.Name, r.RoleCode, r.CanManageOthers, r.AllowedCategories, r.ValidUntil), ct)).ToHttp());

        me.MapDelete("/entities/{id:guid}/representatives/{representativeId:guid}", async (Guid id, Guid representativeId, ICommandHandler<RemoveRepresentativeCommand, EntityDto> h, CancellationToken ct) =>
            (await h.Handle(new RemoveRepresentativeCommand(id, representativeId), ct)).ToHttp());

        me.MapPost("/entities/{id:guid}/transfer-ownership", async (Guid id, TransferRequest r, ICommandHandler<TransferOwnershipCommand, EntityDto> h, CancellationToken ct) =>
            (await h.Handle(new TransferOwnershipCommand(id, r.EmiratesId, r.Name, r.PreviousOwnerRole), ct)).ToHttp());

        me.MapGet("/entities/{id:guid}/can-act", async (Guid id, string? service, IQueryHandler<CanActForEntityQuery, ActingAsDto> h, CancellationToken ct) =>
            (await h.Handle(new CanActForEntityQuery(id, service), ct)).ToHttp());

        // Checked by Applications when a citizen submits: for themselves or an entity, optionally about a record they hold.
        // ("organizationId" is the original parameter name, still accepted.)
        me.MapGet("/applicant-context", async (Guid? entityId, Guid? organizationId, string? service, Guid? itemId,
                IQueryHandler<ResolveApplicantContextQuery, ApplicantContextDto> h, CancellationToken ct) =>
            (await h.Handle(new ResolveApplicantContextQuery(entityId ?? organizationId, service, itemId), ct)).ToHttp());

        // Called by Applications when a registration application is submitted (with the citizen's token).
        me.MapPost("/entity-registrations/check", async (RegistrationCheckRequest r, IQueryHandler<CheckEntityRegistrationQuery, EntityRegistrationCheckDto> h, CancellationToken ct) =>
            (await h.Handle(new CheckEntityRegistrationQuery(r.ServiceCode, r.Data), ct)).ToHttp());

        me.MapGet("/items", async (Dsp.Platform.Web.Lists.ListQuery list, IQueryHandler<GetMyItemsQuery, Dsp.Platform.Application.Lists.ListPage<RegistryItemSummaryDto>> h, CancellationToken ct) =>
            (await h.Handle(new GetMyItemsQuery(list.Request), ct)).ToHttp());

        me.MapGet("/items/{id:guid}", async (Guid id, IQueryHandler<GetMyItemQuery, RegistryItemDto> h, CancellationToken ct) =>
            (await h.Handle(new GetMyItemQuery(id), ct)).ToHttp());
    }
}
