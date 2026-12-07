using Dsp.Registry.Domain.Items;
using Dsp.Platform.Domain;
using Dsp.Registry.Domain.Entities;

namespace Dsp.Registry.Application.Abstractions;

public interface IEntityRepository
{
    /// <summary>Read-only query over all entities, for lists.</summary>
    IQueryable<RegistryEntity> Query();

    /// <summary>Free-text search (identity key, verification reference, name in any language), in SQL.</summary>
    IQueryable<RegistryEntity> Search(IQueryable<RegistryEntity> query, string text);

    Task<RegistryEntity?> GetAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Entities where <paramref name="userId"/> is (or was) a representative; the caller filters by activity.</summary>
    /// <summary>Entities the person is or was linked to (by UAE PASS account or Emirates ID).</summary>
    Task<IReadOnlyList<RegistryEntity>> ListForPersonAsync(Person person, CancellationToken cancellationToken);

    Task<(IReadOnlyList<RegistryEntity> Items, int Total)> SearchAsync(string? query, string? typeCode, EntityStatus? status, int page, int pageSize, CancellationToken cancellationToken);

    Task<bool> ExistsAsync(string identityKey, CancellationToken cancellationToken);

    Task<int> CountOfTypeAsync(string typeCode, CancellationToken cancellationToken);

    Task<RegistryEntity?> FindByVerificationReferenceAsync(string reference, CancellationToken cancellationToken);

    void Add(RegistryEntity entity);
}

public interface IEntityTypeRepository
{
    Task<EntityType?> GetAsync(string code, CancellationToken cancellationToken);

    Task<IReadOnlyList<EntityType>> ListAsync(CancellationToken cancellationToken);

    void Add(EntityType type);
}

/// <summary>
/// Service categories (catalogue topics). Representatives are authorised per category, so acting for an entity in a
/// service checks the service's category.
/// </summary>
public interface IServiceCategories
{
    /// <summary>The category of a service by code; null when the catalogue does not know the service.</summary>
    Task<string?> CategoryOfAsync(string serviceCode, CancellationToken cancellationToken);

    Task<IReadOnlySet<string>> AllAsync(CancellationToken cancellationToken);
}

public interface ILookupConnectorRepository
{
    Task<Dsp.Registry.Domain.Connectors.LookupConnector?> GetAsync(string code, CancellationToken cancellationToken);
    Task<IReadOnlyList<Dsp.Registry.Domain.Connectors.LookupConnector>> ListAsync(CancellationToken cancellationToken);
    void Add(Dsp.Registry.Domain.Connectors.LookupConnector connector);
}

/// <summary>Runs a lookup connector against the external system.</summary>
public interface IExternalLookup
{
    Task<ExternalLookupResult> RunAsync(Dsp.Registry.Domain.Connectors.LookupConnector connector, IReadOnlyDictionary<string, string> identifiers, CancellationToken cancellationToken);
}

/// <param name="Available">False when the external system could not be reached or answered with an error.</param>
public sealed record ExternalLookupResult(bool Available, bool Found, Dsp.Platform.Domain.Localization.LocalizedText? Name, string? Profile);

/// <summary>Validates an entity profile against its type's JSON Schema (draft-07). Returns the canonical JSON.</summary>
public interface IProfileValidator
{
    Task<Result<string>> ValidateAsync(string schemaJson, System.Text.Json.JsonElement? profile, CancellationToken cancellationToken);
}

public interface IRegistryItemRepository
{
    /// <summary>Read-only query over all records, for lists.</summary>
    IQueryable<RegistryItem> Query();

    /// <summary>Free-text search (number, holder id or name), in SQL.</summary>
    IQueryable<RegistryItem> Search(IQueryable<RegistryItem> query, string text);

    Task<RegistryItem?> GetAsync(Guid id, CancellationToken cancellationToken);

    Task<RegistryItem?> FindByVerificationCodeAsync(string code, CancellationToken cancellationToken);

    /// <summary>Records issued before verification codes existed (tracked, for the backfill).</summary>
    Task<IReadOnlyList<RegistryItem>> ListWithoutVerificationCodeAsync(int take, CancellationToken cancellationToken);

    /// <summary>Items held by the person <paramref name="userId"/> or by any of <paramref name="entityIds"/>.</summary>
    Task<IReadOnlyList<RegistryItem>> ListForHoldersAsync(string userId, IReadOnlyCollection<Guid> entityIds, CancellationToken cancellationToken);

    Task<(IReadOnlyList<RegistryItem> Items, int Total)> SearchAsync(string? typeCode, RegistryItemStatus? status, string? query, int page, int pageSize, CancellationToken cancellationToken);

    Task<RegistryItem?> FindIssuedForApplicationAsync(Guid applicationId, string typeCode, CancellationToken cancellationToken);
    Task<IReadOnlyList<RegistryItem>> ListChildrenAsync(Guid parentItemId, CancellationToken cancellationToken);
    /// <summary>Active items expiring within <paramref name="withinDays"/> (tracked, for reminders).</summary>
    Task<IReadOnlyList<RegistryItem>> ListExpiringAsync(DateTimeOffset now, int withinDays, int take, CancellationToken cancellationToken);
    Task<IReadOnlyList<RegistryItem>> ListDueForExpiryAsync(DateTimeOffset now, int take, CancellationToken cancellationToken);

    void Add(RegistryItem item);
}

public interface IRegistryItemTypeRepository
{
    Task<RegistryItemType?> GetAsync(string code, CancellationToken cancellationToken);

    Task<IReadOnlyList<RegistryItemType>> ListAsync(CancellationToken cancellationToken);

    void Add(RegistryItemType type);
}
