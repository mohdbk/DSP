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
/// Entity registration through a reviewed application (started from the citizen's profile, not the catalogue). The
/// application data follows a convention:
/// <code>
/// { "entity": { "typeCode": "organization", "identifiers": { … }, "name": { "en": "…", "ar": "…" }, "profile": { … } },
///   "representative": { "roleCode": "owner", "validUntil": "2027-12-31T00:00:00Z", "allowedCategories": [ "trademarks" ] },
///   "termsAccepted": true }
/// </code>
/// The same checks run when the citizen submits (so bad data never reaches an officer) and when the workflow registers
/// the entity after approval.
/// </summary>
internal static class EntityRegistrations
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    internal sealed record Request(
        EntityType Type, Dictionary<string, string> Identifiers, LocalizedText Name, string Profile, EntityRole Role, DateTimeOffset? ValidUntil,
        IReadOnlyList<string> AllowedCategories);

    private sealed record Body(EntityPart? Entity, RepresentativePart? Representative, bool TermsAccepted);

    private sealed record EntityPart(string? TypeCode, Dictionary<string, string>? Identifiers, LocalizedText? Name, JsonElement? Profile);

    private sealed record RepresentativePart(string? RoleCode, DateTimeOffset? ValidUntil, List<string>? AllowedCategories, List<string>? AllowedServices);

    public static async Task<Result<Request>> ParseAsync(
        string? serviceCode, string data, IEntityTypeRepository types, IEntityRepository entities, IProfileValidator profiles, IServiceCategories categories,
        DateTimeOffset now, CancellationToken ct)
    {
        Body? body;
        try
        {
            body = JsonSerializer.Deserialize<Body>(string.IsNullOrWhiteSpace(data) ? "{}" : data, Json);
        }
        catch (JsonException)
        {
            return EntityErrors.Field("entity", Message.Of("entity.dataInvalid", "The registration data could not be read."));
        }

        if (body?.Entity is not { TypeCode: { Length: > 0 } typeCode } part)
        {
            return EntityErrors.Field("entity/typeCode", Message.Of("entity.typeRequired", "Choose what to register."));
        }

        if (await types.GetAsync(typeCode, ct) is not { IsActive: true } type)
        {
            return EntityErrors.TypeNotFound(typeCode);
        }

        if (serviceCode is not null && !string.Equals(type.RegistrationServiceCode, serviceCode, StringComparison.OrdinalIgnoreCase))
        {
            return EntityErrors.Field("entity/typeCode", Message.Of("entity.typeNotForService", "This service does not register this kind of entity."));
        }

        if (!body.TermsAccepted)
        {
            return EntityErrors.Field("termsAccepted", Message.Of("entity.terms", "Accept the terms and conditions."));
        }

        var identifiers = type.NormalizeIdentifiers(part.Identifiers);
        if (identifiers.IsFailure)
        {
            return identifiers.Error;
        }

        if (await entities.ExistsAsync(type.IdentityKey(identifiers.Value), ct))
        {
            return EntityErrors.Duplicate(type.Name.Get("en"));
        }

        if (part.Name is null || part.Name.IsEmpty)
        {
            return EntityErrors.Field("entity/name", Messages.Required);
        }

        var profile = await profiles.ValidateAsync(type.ProfileSchema, part.Profile, ct);
        if (profile.IsFailure)
        {
            return profile.Error;
        }

        var role = type.CheckRegistrantRole(body.Representative?.RoleCode, body.Representative?.ValidUntil, now);
        if (role.IsFailure)
        {
            return role.Error;
        }

        var allowedCategories = body.Representative?.AllowedCategories ?? body.Representative?.AllowedServices ?? [];
        if (await Lookups.CheckCategoriesAsync(categories, allowedCategories, "representative/allowedCategories", ct) is { } badCategories)
        {
            return badCategories;
        }

        return new Request(type, identifiers.Value, part.Name, profile.Value, role.Value, body.Representative?.ValidUntil,
            body.Representative?.AllowedCategories ?? body.Representative?.AllowedServices ?? []);
    }
}

/// <summary>
/// The result of a registration check. Errors carry their translation keys (<see cref="Text"/>, <see cref="Fields"/>) so the
/// caller can answer in the reader's language; <see cref="Message"/> and <see cref="Errors"/> are the same in English.
/// </summary>
public sealed record EntityRegistrationCheckDto(
    bool Valid, string? Code, string? Message, IReadOnlyDictionary<string, string[]>? Errors,
    Dsp.Platform.Domain.Message? Text = null, IReadOnlyDictionary<string, Dsp.Platform.Domain.Message[]>? Fields = null);

/// <summary>Checks registration data before the application is submitted (called by Applications with the citizen's token).</summary>
public sealed record CheckEntityRegistrationQuery(string ServiceCode, JsonElement Data) : IQuery<EntityRegistrationCheckDto>;

internal sealed class CheckEntityRegistrationHandler(IEntityTypeRepository types, IEntityRepository entities, IProfileValidator profiles, IServiceCategories categories, TimeProvider clock)
    : IQueryHandler<CheckEntityRegistrationQuery, EntityRegistrationCheckDto>
{
    public async Task<Result<EntityRegistrationCheckDto>> Handle(CheckEntityRegistrationQuery q, CancellationToken cancellationToken)
    {
        var parsed = await EntityRegistrations.ParseAsync(q.ServiceCode, q.Data.GetRawText(), types, entities, profiles, categories, clock.GetUtcNow(), cancellationToken);
        return parsed.IsSuccess
            ? new EntityRegistrationCheckDto(true, null, null, null)
            : new EntityRegistrationCheckDto(false, parsed.Error.Code, parsed.Error.Description, parsed.Error.Details, parsed.Error.Text, parsed.Error.FieldMessages);
    }
}

/// <summary>Registers the entity of an approved registration application (from a workflow step). Idempotent per application.</summary>
public sealed record RegisterEntityFromApplicationCommand(RegisterEntityFromApplication Request) : ICommand<Guid>;

internal sealed class RegisterEntityFromApplicationHandler(
    IEntityTypeRepository types, IEntityRepository entities, IProfileValidator profiles, IServiceCategories categories, IUnitOfWork uow, TimeProvider clock)
    : ICommandHandler<RegisterEntityFromApplicationCommand, Guid>
{
    public async Task<Result<Guid>> Handle(RegisterEntityFromApplicationCommand command, CancellationToken cancellationToken)
    {
        var r = command.Request;
        if (await entities.FindByVerificationReferenceAsync(r.ReferenceNumber, cancellationToken) is { } existing)
        {
            return existing.Id; // the step ran again
        }

        var now = clock.GetUtcNow();
        var parsed = await EntityRegistrations.ParseAsync(null, r.Data, types, entities, profiles, categories, now, cancellationToken);
        if (parsed.IsFailure)
        {
            return parsed.Error;
        }

        var p = parsed.Value;
        var created = RegistryEntity.Register(p.Type, p.Identifiers, p.Name, p.Profile, Person.Of(r.ApplicantUserId, r.ApplicantEmiratesId), LocalizedText.From(r.ApplicantName), now,
            p.Role, p.ValidUntil, p.AllowedCategories, verificationReference: r.ReferenceNumber);
        if (created.IsFailure)
        {
            return created.Error;
        }

        entities.Add(created.Value);
        await uow.SaveChangesAsync(cancellationToken);
        return created.Value.Id;
    }
}
