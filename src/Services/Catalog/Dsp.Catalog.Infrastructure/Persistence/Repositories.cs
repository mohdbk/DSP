using Dsp.Catalog.Application.Abstractions;
using Dsp.Catalog.Domain.Services;
using Dsp.Catalog.Domain.Topics;
using Microsoft.EntityFrameworkCore;

namespace Dsp.Catalog.Infrastructure.Persistence;

internal sealed class ServiceRepository(CatalogDbContext db) : IServiceRepository
{
    public async Task<CatalogService?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        db.Services.Local.FirstOrDefault(s => s.Id == id) ?? await db.Services.FirstOrDefaultAsync(s => s.Id == id, cancellationToken);

    public Task<CatalogService?> GetBySlugAsync(string slug, CancellationToken cancellationToken) =>
        db.Services.FirstOrDefaultAsync(s => s.Slug == slug, cancellationToken);

    public Task<CatalogService?> GetByCodeAsync(string code, CancellationToken cancellationToken) =>
        db.Services.FirstOrDefaultAsync(s => s.Code == code, cancellationToken);

    public async Task<IReadOnlyList<CatalogService>> ListPublicAsync(IReadOnlyList<IReadOnlyList<string>> wordGroups, string? compactQuery, CancellationToken cancellationToken)
    {
        var query = db.Services.AsNoTracking().Where(s => s.IsActive && s.PublishedVersion != null && !s.IsHidden);
        if (wordGroups.Count > 0)
        {
            // (every group matches, each group = any of its words) OR the query without spaces matches the text without spaces
            var s = System.Linq.Expressions.Expression.Parameter(typeof(CatalogService), "s");
            var text = System.Linq.Expressions.Expression.Property(s, nameof(CatalogService.SearchText));
            var contains = typeof(string).GetMethod(nameof(string.Contains), [typeof(string)])!;
            System.Linq.Expressions.Expression all = System.Linq.Expressions.Expression.Constant(true);
            foreach (var group in wordGroups)
            {
                var any = group.Select(word => (System.Linq.Expressions.Expression)System.Linq.Expressions.Expression.Call(text, contains, System.Linq.Expressions.Expression.Constant(word)))
                    .Aggregate(System.Linq.Expressions.Expression.OrElse);
                all = System.Linq.Expressions.Expression.AndAlso(all, any);
            }

            if (!string.IsNullOrEmpty(compactQuery))
            {
                var squashed = System.Linq.Expressions.Expression.Call(text, typeof(string).GetMethod(nameof(string.Replace), [typeof(string), typeof(string)])!,
                    System.Linq.Expressions.Expression.Constant(" "), System.Linq.Expressions.Expression.Constant(string.Empty));
                all = System.Linq.Expressions.Expression.OrElse(all, System.Linq.Expressions.Expression.Call(squashed, contains, System.Linq.Expressions.Expression.Constant(compactQuery)));
            }

            query = query.Where(System.Linq.Expressions.Expression.Lambda<Func<CatalogService, bool>>(all, s));
        }

        return await query.ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<CatalogService>> ListAllAsync(CancellationToken cancellationToken) =>
        await db.Services.AsNoTracking().ToListAsync(cancellationToken);

    public Task<bool> CodeOrSlugTakenAsync(string code, string slug, Guid? excludingId, CancellationToken cancellationToken) =>
        db.Services.AnyAsync(s => (s.Code == code || s.Slug == slug) && s.Id != excludingId, cancellationToken);

    public async Task<Dictionary<string, int>> CountPublicByTopicAsync(CancellationToken cancellationToken) =>
        await db.Services.Where(s => s.IsActive && s.PublishedVersion != null && !s.IsHidden)
            .GroupBy(s => s.Topic).Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count, cancellationToken);

    public void Add(CatalogService service) => db.Services.Add(service);
}

internal sealed class TopicRepository(CatalogDbContext db) : ITopicRepository
{
    public async Task<Topic?> GetAsync(string slug, CancellationToken cancellationToken) =>
        db.Topics.Local.FirstOrDefault(t => t.Id == slug) ?? await db.Topics.FirstOrDefaultAsync(t => t.Id == slug, cancellationToken);

    public async Task<IReadOnlyList<Topic>> ListAsync(CancellationToken cancellationToken) =>
        await db.Topics.AsNoTracking().OrderBy(t => t.Order).ToListAsync(cancellationToken);

    public void Add(Topic topic) => db.Topics.Add(topic);
}

internal sealed class SearchSynonymRepository(CatalogDbContext db) : ISearchSynonymRepository
{
    public async Task<Dsp.Catalog.Domain.Search.SearchSynonym?> GetAsync(string term, CancellationToken cancellationToken) =>
        db.Synonyms.Local.FirstOrDefault(s => s.Id == term) ?? await db.Synonyms.FirstOrDefaultAsync(s => s.Id == term, cancellationToken);

    public async Task<IReadOnlyList<Dsp.Catalog.Domain.Search.SearchSynonym>> ListAsync(CancellationToken cancellationToken) =>
        await db.Synonyms.AsNoTracking().ToListAsync(cancellationToken);

    public void Add(Dsp.Catalog.Domain.Search.SearchSynonym synonym) => db.Synonyms.Add(synonym);

    public void Remove(Dsp.Catalog.Domain.Search.SearchSynonym synonym) => db.Synonyms.Remove(synonym);
}
