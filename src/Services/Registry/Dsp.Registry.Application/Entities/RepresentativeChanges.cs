using System.Text.Json;
using Dsp.Contracts.Registry;
using Dsp.Platform.Application.Abstractions;
using Dsp.Platform.Application.Messaging;
using Dsp.Platform.Domain;
using Dsp.Platform.Domain.Localization;
using Dsp.Registry.Application.Abstractions;
using Dsp.Registry.Domain.Entities;

namespace Dsp.Registry.Application.Entities;

/// <summary>
/// The owner hands the entity to someone else (portal). The new owner is found by Emirates ID: a current representative is
/// promoted, anyone else is added. The previous owner stays in <see cref="PreviousOwnerRole"/>, or leaves when it is null.
/// </summary>
public sealed record TransferOwnershipCommand(Guid EntityId, string EmiratesId, LocalizedText? Name, string? PreviousOwnerRole) : ICommand<EntityDto>;

internal sealed class TransferOwnershipHandler(IEntityRepository entities, IEntityTypeRepository types, ICurrentUser user, IUnitOfWork uow, TimeProvider clock)
    : ICommandHandler<TransferOwnershipCommand, EntityDto>
{
    public async Task<Result<EntityDto>> Handle(TransferOwnershipCommand c, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var me = user.Person();
        if (await Lookups.MineAsync(entities, c.EntityId, me, cancellationToken) is not { } entity)
        {
            return EntityErrors.NotFound(c.EntityId);
        }

        entity.Recognise(me, now, user.Name);
        if (entity.MainRepresentative is not { } owner || !owner.Matches(me) || entity.RepresentativeFor(me, now) is null)
        {
            return Error.Forbidden("Registry.NotOwner", "Only the owner can transfer the entity.");
        }

        var type = await types.GetAsync(entity.TypeCode, cancellationToken) ?? throw new InvalidOperationException($"Entity type {entity.TypeCode} is missing.");
        var result = entity.TransferOwnership(type, Person.ByEmiratesId(c.EmiratesId), c.Name ?? LocalizedText.Empty, Blank(c.PreviousOwnerRole), user.UserId, now);
        if (result.IsFailure)
        {
            return result.Error;
        }

        await uow.SaveChangesAsync(cancellationToken);
        return entity.ToDto(type, me, now);
    }

    private static string? Blank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

/// <summary>
/// Applies a representative change from an approved application (workflow step). Idempotent: when the change is already in
/// place (the step ran again) it succeeds without changing anything.
/// </summary>
public sealed record ChangeEntityRepresentativesCommand(ChangeEntityRepresentatives Request) : ICommand<Unit>;

internal sealed class ChangeEntityRepresentativesHandler(
    IEntityRepository entities, IEntityTypeRepository types, IServiceCategories categories, IUnitOfWork uow, TimeProvider clock)
    : ICommandHandler<ChangeEntityRepresentativesCommand, Unit>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private sealed record Body(PersonPart? Person, RepresentativePart? Representative);

    private sealed record PersonPart(string? EmiratesId, LocalizedText? Name);

    private sealed record RepresentativePart(string? RoleCode, DateTimeOffset? ValidUntil, List<string>? AllowedCategories, bool CanManageOthers);

    public async Task<Result<Unit>> Handle(ChangeEntityRepresentativesCommand command, CancellationToken cancellationToken)
    {
        var r = command.Request;
        var now = clock.GetUtcNow();
        if (await entities.GetAsync(r.EntityId, cancellationToken) is not { } entity)
        {
            return EntityErrors.NotFound(r.EntityId);
        }

        Body? body;
        try
        {
            body = JsonSerializer.Deserialize<Body>(string.IsNullOrWhiteSpace(r.Data) ? "{}" : r.Data, Json);
        }
        catch (JsonException)
        {
            return EntityErrors.Field("person", Message.Of("entity.dataInvalid", "The registration data could not be read."));
        }

        var person = Person.ByEmiratesId(body?.Person?.EmiratesId);
        if (!person.IsKnown)
        {
            return EntityErrors.Field("person/emiratesId", Message.Of("entity.applicationEmiratesId", "The application has no valid Emirates ID for the person."));
        }

        var name = body?.Person?.Name ?? LocalizedText.Empty;
        var type = await types.GetAsync(entity.TypeCode, cancellationToken) ?? throw new InvalidOperationException($"Entity type {entity.TypeCode} is missing.");
        var actor = $"application:{r.ReferenceNumber}";
        Result result;
        switch (r.Action.Trim().ToLowerInvariant())
        {
            case "add":
                if (entity.RepresentativeFor(person, now) is not null)
                {
                    return Unit.Value; // already added (the step ran again)
                }

                var rep = body?.Representative;
                if (await Lookups.CheckCategoriesAsync(categories, rep?.AllowedCategories, "representative/allowedCategories", cancellationToken) is { } bad)
                {
                    return bad;
                }

                var added = entity.AddRepresentative(type, person, name, rep?.RoleCode ?? string.Empty, rep?.CanManageOthers ?? false, rep?.AllowedCategories,
                    rep?.ValidUntil, actor, now);
                result = added.IsSuccess ? Result.Success() : added.Error;
                break;
            case "remove":
                if (!entity.Representatives.Any(x => x.RemovedAt is null && x.Matches(person)))
                {
                    return Unit.Value; // already removed
                }

                result = entity.RemoveRepresentative(person, actor, now);
                break;
            case "transferownership":
                if (entity.MainRepresentative is { } owner && owner.Matches(person))
                {
                    return Unit.Value; // already transferred
                }

                result = entity.TransferOwnership(type, person, name, string.IsNullOrWhiteSpace(r.PreviousOwnerRole) ? null : r.PreviousOwnerRole.Trim(), actor, now);
                break;
            default:
                return EntityErrors.Field("action", Message.Of("entity.unknownChange", "This change to representatives is not recognised: {{action}}.", ("action", r.Action)));
        }

        if (result.IsFailure)
        {
            return result.Error;
        }

        await uow.SaveChangesAsync(cancellationToken);
        return Unit.Value;
    }
}
