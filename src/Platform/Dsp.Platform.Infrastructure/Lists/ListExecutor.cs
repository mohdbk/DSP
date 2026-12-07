using Dsp.Platform.Application.Lists;
using Dsp.Platform.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query;

namespace Dsp.Platform.Infrastructure.Lists;

/// <summary>
/// Runs a <see cref="ListSpec{T}"/>: validates the request, filters, counts, sorts and pages, and counts facets (each
/// facet ignores its own field's filter, so the other values stay selectable). EF Core sources run in SQL; any other
/// source (an in-memory list) runs in memory with the same semantics.
/// </summary>
public sealed class ListExecutor : IListExecutor
{
    public Task<Result<ListPage<T>>> ExecuteAsync<T>(IQueryable<T> source, ListSpec<T> spec, ListRequest request, CancellationToken cancellationToken) =>
        ExecuteAsync(source, spec, request, x => x, cancellationToken);

    public async Task<Result<ListPage<TOut>>> ExecuteAsync<T, TOut>(IQueryable<T> source, ListSpec<T> spec, ListRequest request,
        System.Linq.Expressions.Expression<Func<T, TOut>> projection, CancellationToken cancellationToken)
    {
        if (spec.Validate(request) is { } error)
        {
            return error;
        }

        var sql = source.Provider is IAsyncQueryProvider;
        var pageSize = Math.Clamp(request.PageSize, 1, ListRequest.MaxPageSize);
        var page = Math.Max(1, request.Page);
        var filtered = spec.ApplyFilters(source, request);
        var total = sql ? await filtered.CountAsync(cancellationToken) : filtered.Count();
        var ordered = spec.ApplySort(filtered, request).Skip((page - 1) * pageSize).Take(pageSize).Select(projection);
        var items = sql ? await ordered.ToListAsync(cancellationToken) : ordered.ToList();

        Dictionary<string, IReadOnlyList<FacetCount>>? facets = null;
        if (request.Facets.Count > 0)
        {
            facets = new Dictionary<string, IReadOnlyList<FacetCount>>(StringComparer.OrdinalIgnoreCase);
            foreach (var field in request.Facets.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                var grouped = spec.GetFacet(field).Group(spec.ApplyFilters(source, request, exceptField: field));
                var rows = sql ? await grouped.ToListAsync(cancellationToken) : grouped.ToList();
                facets[field] = [.. rows.Select(r => r.ToCount()).Where(c => c.Value.Length > 0).OrderByDescending(c => c.Count).ThenBy(c => c.Value, StringComparer.Ordinal)];
            }
        }

        return new ListPage<TOut>(items, page, pageSize, total, facets);
    }
}
