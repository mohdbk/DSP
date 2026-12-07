using Dsp.Platform.Application.Lists;
using System.Text.Json;
using Dsp.Platform.Application.Abstractions;
using Dsp.Platform.Application.Messaging;
using Dsp.Platform.Domain;
using Dsp.Platform.Domain.Localization;
using Dsp.Registry.Application.Abstractions;
using Dsp.Registry.Domain.Connectors;
using Dsp.Registry.Domain.Entities;

namespace Dsp.Registry.Application.Entities;

public sealed record EntityLookupDto(bool Available, bool Found, LocalizedText? Name, JsonElement? Profile, string? Message);

/// <summary>Looks an entity up in the external system its type is connected to (e.g. the licensing system), to pre-fill the registration form.</summary>
public sealed record LookupEntityQuery(string TypeCode, IReadOnlyDictionary<string, string>? Identifiers) : IQuery<EntityLookupDto>;

internal sealed class LookupEntityHandler(IEntityTypeRepository types, ILookupConnectorRepository connectors, IExternalLookup lookup)
    : IQueryHandler<LookupEntityQuery, EntityLookupDto>
{
    public async Task<Result<EntityLookupDto>> Handle(LookupEntityQuery q, CancellationToken cancellationToken)
    {
        if (await types.GetAsync(q.TypeCode, cancellationToken) is not { IsActive: true } type)
        {
            return EntityErrors.TypeNotFound(q.TypeCode);
        }

        if (type.LookupConnectorCode is not { } code || await connectors.GetAsync(code, cancellationToken) is not { IsActive: true } connector)
        {
            return Error.Conflict("Registry.NoLookup", "This kind of entity cannot be looked up.");
        }

        var identifiers = type.NormalizeIdentifiers(q.Identifiers);
        if (identifiers.IsFailure)
        {
            return identifiers.Error;
        }

        var result = await lookup.RunAsync(connector, identifiers.Value, cancellationToken);
        JsonElement? profile = null;
        if (result.Profile is { } json)
        {
            using var document = JsonDocument.Parse(json);
            profile = document.RootElement.Clone();
        }

        return new EntityLookupDto(result.Available, result.Found, result.Name, profile,
            !result.Available ? "The external system is not available at the moment; fill in the details yourself."
            : !result.Found ? "No record was found for these details." : null);
    }
}

// ---------- Connectors (back office) ----------

public sealed record LookupConnectorDto(
    string Code, LocalizedText Name, string UrlTemplate, IReadOnlyDictionary<string, string> Headers, int TimeoutSeconds,
    IReadOnlyDictionary<string, string> NamePaths, IReadOnlyDictionary<string, string> ProfileMapping, bool IsActive);

internal static class ConnectorMapping
{
    public static LookupConnectorDto ToDto(this LookupConnector c) =>
        new(c.Id, c.Name, c.UrlTemplate, c.Headers, c.TimeoutSeconds, c.NamePaths, c.ProfileMapping, c.IsActive);
}

public sealed record ListLookupConnectorsQuery(ListRequest List) : IQuery<ListPage<LookupConnectorDto>>;

internal sealed class ListLookupConnectorsHandler(ILookupConnectorRepository connectors, IListExecutor lists) : IQueryHandler<ListLookupConnectorsQuery, ListPage<LookupConnectorDto>>
{
    private static readonly ListSpec<LookupConnectorDto> Spec = new ListSpec<LookupConnectorDto>()
        .Search((q, text) => q.Where(c => c.Code.Contains(text, StringComparison.OrdinalIgnoreCase) || c.UrlTemplate.Contains(text, StringComparison.OrdinalIgnoreCase)
            || c.Name.Values.Values.Any(v => v.Contains(text, StringComparison.OrdinalIgnoreCase))))
        .Sort("code", c => c.Code)
        .DefaultSort("code")
        .FilterBool("isActive", c => c.IsActive)
        .Facet("isActive", c => c.IsActive);

    public async Task<Result<ListPage<LookupConnectorDto>>> Handle(ListLookupConnectorsQuery query, CancellationToken cancellationToken) =>
        await lists.ExecuteAsync((await connectors.ListAsync(cancellationToken)).Select(c => c.ToDto()).AsQueryable(), Spec, query.List, cancellationToken);
}

public sealed record UpsertLookupConnectorCommand(
    string Code, LocalizedText Name, string UrlTemplate, IReadOnlyDictionary<string, string>? Headers, int TimeoutSeconds,
    IReadOnlyDictionary<string, string>? NamePaths, IReadOnlyDictionary<string, string>? ProfileMapping, bool IsActive) : ICommand<LookupConnectorDto>;

internal sealed class UpsertLookupConnectorHandler(ILookupConnectorRepository connectors, ICurrentUser user, IUnitOfWork uow, TimeProvider clock, LanguageSettings languages)
    : ICommandHandler<UpsertLookupConnectorCommand, LookupConnectorDto>
{
    public async Task<Result<LookupConnectorDto>> Handle(UpsertLookupConnectorCommand c, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        LookupConnector connector;
        if (await connectors.GetAsync(c.Code, cancellationToken) is { } existing)
        {
            var updated = existing.Update(c.Name, c.UrlTemplate, c.Headers, c.TimeoutSeconds, c.NamePaths, c.ProfileMapping, user.UserId, now, languages.RequiredCodes);
            if (updated.IsFailure)
            {
                return updated.Error;
            }

            connector = existing;
        }
        else
        {
            var created = LookupConnector.Create(c.Code, c.Name, c.UrlTemplate, c.Headers, c.TimeoutSeconds, c.NamePaths, c.ProfileMapping, user.UserId, now, languages.RequiredCodes);
            if (created.IsFailure)
            {
                return created.Error;
            }

            connector = created.Value;
            connectors.Add(connector);
        }

        connector.SetActive(c.IsActive, user.UserId, now);
        await uow.SaveChangesAsync(cancellationToken);
        return connector.ToDto();
    }
}
