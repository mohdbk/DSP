namespace Dsp.Platform.Application.Lists;

/// <summary>One sort key of a list request: a field name, ascending or descending.</summary>
public sealed record SortTerm(string Field, bool Descending);

/// <summary>A range filter (<c>f.&lt;field&gt;.from</c> / <c>f.&lt;field&gt;.to</c>), inclusive; either end may be open.</summary>
public sealed record RangeFilter(string? From, string? To);

/// <summary>
/// The one list query every list endpoint accepts: free-text <see cref="Search"/>, <see cref="Sort"/> keys, 1-based
/// paging, value filters (several values of one field are OR-ed, fields are AND-ed), range filters and the fields to
/// return facet counts for. Parsed from <c>q, sort, page, pageSize, f.&lt;field&gt;, f.&lt;field&gt;.from/.to, facets</c>.
/// </summary>
public sealed record ListRequest(
    string? Search,
    IReadOnlyList<SortTerm> Sort,
    int Page,
    int PageSize,
    IReadOnlyDictionary<string, IReadOnlyList<string>> Filters,
    IReadOnlyDictionary<string, RangeFilter> Ranges,
    IReadOnlyList<string> Facets)
{
    public const int DefaultPageSize = 20;
    public const int MaxPageSize = 100;

    public static ListRequest Default { get; } = new(null, [], 1, DefaultPageSize, new Dictionary<string, IReadOnlyList<string>>(), new Dictionary<string, RangeFilter>(), []);

    /// <summary>The values of a filter, or none.</summary>
    public IReadOnlyList<string> Values(string field) => Filters.TryGetValue(field, out var v) ? v : [];

    /// <summary>The single value of a filter, or null.</summary>
    public string? Value(string field) => Values(field) is [var single, ..] ? single : null;

    public ListRequest WithFilter(string field, params string[] values)
    {
        var filters = new Dictionary<string, IReadOnlyList<string>>(Filters, StringComparer.OrdinalIgnoreCase) { [field] = values };
        return this with { Filters = filters };
    }
}

/// <summary>A page of a list, with optional facet counts (value → count) per requested field.</summary>
public sealed record ListPage<T>(
    IReadOnlyList<T> Items,
    int Page,
    int PageSize,
    int TotalCount,
    IReadOnlyDictionary<string, IReadOnlyList<FacetCount>>? Facets = null)
{
    public ListPage<TOut> Map<TOut>(Func<T, TOut> map) => new([.. Items.Select(map)], Page, PageSize, TotalCount, Facets);
}

public sealed record FacetCount(string Value, int Count);
