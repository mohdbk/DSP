using Dsp.Catalog.Domain.Search;
using Dsp.Catalog.Domain.Services;
using Dsp.Catalog.Domain.Topics;
using Dsp.Platform.Domain;

namespace Dsp.Catalog.Application.Abstractions;

public interface IServiceRepository
{
    Task<CatalogService?> GetAsync(Guid id, CancellationToken cancellationToken);
    Task<CatalogService?> GetBySlugAsync(string slug, CancellationToken cancellationToken);
    Task<CatalogService?> GetByCodeAsync(string code, CancellationToken cancellationToken);
    /// <summary>
    /// Published, active, listed services matching a search: every word group must match (a group is a word and its
    /// synonyms, any of which may match), or the whole query with spaces removed may match ("trade mark" → "trademark").
    /// </summary>
    Task<IReadOnlyList<CatalogService>> ListPublicAsync(IReadOnlyList<IReadOnlyList<string>> wordGroups, string? compactQuery, CancellationToken cancellationToken);
    Task<IReadOnlyList<CatalogService>> ListAllAsync(CancellationToken cancellationToken);
    Task<bool> CodeOrSlugTakenAsync(string code, string slug, Guid? excludingId, CancellationToken cancellationToken);
    Task<Dictionary<string, int>> CountPublicByTopicAsync(CancellationToken cancellationToken);
    void Add(CatalogService service);
}

public interface ISearchSynonymRepository
{
    Task<SearchSynonym?> GetAsync(string term, CancellationToken cancellationToken);
    Task<IReadOnlyList<SearchSynonym>> ListAsync(CancellationToken cancellationToken);
    void Add(SearchSynonym synonym);
    void Remove(SearchSynonym synonym);
}

/// <summary>The Catalog's copy of published Service Studio processes (see <see cref="Dsp.Catalog.Domain.Workflows.KnownProcess"/>).</summary>
public interface IKnownProcessRepository
{
    Task<Dsp.Catalog.Domain.Workflows.KnownProcess?> GetAsync(string id, CancellationToken cancellationToken);
    Task<IReadOnlyList<Dsp.Catalog.Domain.Workflows.KnownProcess>> ListAsync(CancellationToken cancellationToken);
    void Add(Dsp.Catalog.Domain.Workflows.KnownProcess process);
}

public interface ITopicRepository
{
    Task<Topic?> GetAsync(string slug, CancellationToken cancellationToken);
    Task<IReadOnlyList<Topic>> ListAsync(CancellationToken cancellationToken);
    void Add(Topic topic);
}

/// <summary>Checks that a form schema is a valid JSON Schema (draft-07).</summary>
public interface IJsonSchemaChecker
{
    Task<Result> CheckSchemaAsync(string schemaJson, CancellationToken cancellationToken);
}
