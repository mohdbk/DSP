using System.Globalization;
using System.Linq.Expressions;
using Dsp.Platform.Domain;

namespace Dsp.Platform.Application.Lists;

/// <summary>
/// What one list allows: the fields it sorts by, the filters and facets it supports, how free text is searched and the
/// default order. Unknown fields in a request are refused (with the allowed ones), so the API surface stays explicit.
/// Specs are pure LINQ: the same spec runs on EF Core (translated to SQL) or on an in-memory list.
/// </summary>
public sealed class ListSpec<T>
{
    private readonly Dictionary<string, Func<IQueryable<T>, bool, bool, IQueryable<T>>> _sorts = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Func<IQueryable<T>, IReadOnlyList<string>, IQueryable<T>>> _filters = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Func<IQueryable<T>, RangeFilter, IQueryable<T>>> _ranges = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, IFacet> _facets = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Func<IQueryable<T>, string, IReadOnlyList<string>, IQueryable<T>>> _prefixFilters = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<SortTerm> _defaultSort = [];
    private Func<IQueryable<T>, string, IQueryable<T>>? _search;

    public IReadOnlyCollection<string> SortFields => _sorts.Keys;
    public IReadOnlyCollection<string> FilterFields => [.. _filters.Keys.Concat(_ranges.Keys).Distinct(StringComparer.OrdinalIgnoreCase)];
    public IReadOnlyCollection<string> FacetFields => _facets.Keys;

    public ListSpec<T> Sort<TKey>(string field, Expression<Func<T, TKey>> key)
    {
        _sorts[field] = (query, descending, first) => (first, descending) switch
        {
            (true, false) => query.OrderBy(key),
            (true, true) => query.OrderByDescending(key),
            (false, false) => ((IOrderedQueryable<T>)query).ThenBy(key),
            _ => ((IOrderedQueryable<T>)query).ThenByDescending(key),
        };
        return this;
    }

    /// <summary>The order used when the request has none; the first key also breaks ties after the requested keys.</summary>
    public ListSpec<T> DefaultSort(params string[] fields)
    {
        _defaultSort.Clear();
        _defaultSort.AddRange(fields.Select(f => f.StartsWith('-') ? new SortTerm(f[1..], true) : new SortTerm(f, false)));
        return this;
    }

    public ListSpec<T> Search(Func<IQueryable<T>, string, IQueryable<T>> search)
    {
        _search = search;
        return this;
    }

    /// <summary>A filter receiving all values of <c>f.&lt;field&gt;</c> (OR semantics are the filter's to implement).</summary>
    public ListSpec<T> Filter(string field, Func<IQueryable<T>, IReadOnlyList<string>, IQueryable<T>> filter)
    {
        _filters[field] = filter;
        return this;
    }

    /// <summary>
    /// Open-ended filters sharing a prefix, e.g. <c>f.data.student/fullName=ahmed</c> with prefix "data.": the filter gets
    /// the rest of the name ("student/fullName") and the values.
    /// </summary>
    public ListSpec<T> FilterPrefix(string prefix, Func<IQueryable<T>, string, IReadOnlyList<string>, IQueryable<T>> filter)
    {
        _prefixFilters[prefix] = filter;
        return this;
    }

    /// <summary>Equality filter on a string key: any of the values matches.</summary>
    public ListSpec<T> FilterIn(string field, Expression<Func<T, string?>> key) =>
        Filter(field, (query, values) => query.Where(In(key, values)));

    /// <summary>Equality filter on an enum key, values given by name (case-insensitive); unknown names match nothing.</summary>
    public ListSpec<T> FilterEnum<TEnum>(string field, Expression<Func<T, TEnum>> key)
        where TEnum : struct, Enum =>
        Filter(field, (query, values) =>
        {
            var parsed = values.Select(v => Enum.TryParse<TEnum>(v, ignoreCase: true, out var e) ? e : (TEnum?)null).OfType<TEnum>().ToList();
            var parameter = key.Parameters[0];
            var body = Expression.Call(Expression.Constant(parsed), typeof(List<TEnum>).GetMethod(nameof(List<TEnum>.Contains))!, key.Body);
            return query.Where(Expression.Lambda<Func<T, bool>>(body, parameter));
        });

    /// <summary>true/false filter.</summary>
    public ListSpec<T> FilterBool(string field, Expression<Func<T, bool>> key) =>
        Filter(field, (query, values) => values.Count == 0 || !bool.TryParse(values[0], out var wanted)
            ? query
            : query.Where(Expression.Lambda<Func<T, bool>>(Expression.Equal(key.Body, Expression.Constant(wanted)), key.Parameters)));

    /// <summary>Inclusive range filter on a date (ISO 8601; a date alone means the whole day for "to").</summary>
    public ListSpec<T> RangeDate(string field, Expression<Func<T, DateTimeOffset?>> key)
    {
        _ranges[field] = (query, range) =>
        {
            if (ParseDate(range.From, endOfDay: false) is { } from)
            {
                query = query.Where(Compare(key, from, ExpressionType.GreaterThanOrEqual));
            }

            if (ParseDate(range.To, endOfDay: true) is { } to)
            {
                query = query.Where(Compare(key, to, ExpressionType.LessThanOrEqual));
            }

            return query;
        };
        return this;
    }

    /// <summary>Inclusive numeric range.</summary>
    public ListSpec<T> RangeNumber(string field, Expression<Func<T, decimal?>> key)
    {
        _ranges[field] = (query, range) =>
        {
            if (decimal.TryParse(range.From, NumberStyles.Number, CultureInfo.InvariantCulture, out var from))
            {
                query = query.Where(Compare(key, (decimal?)from, ExpressionType.GreaterThanOrEqual));
            }

            if (decimal.TryParse(range.To, NumberStyles.Number, CultureInfo.InvariantCulture, out var to))
            {
                query = query.Where(Compare(key, (decimal?)to, ExpressionType.LessThanOrEqual));
            }

            return query;
        };
        return this;
    }

    /// <summary>A facet over a multi-valued field (e.g. audiences): each value of each row is counted.</summary>
    public ListSpec<T> FacetMany(string field, Expression<Func<T, IEnumerable<string>>> keys)
    {
        _facets[field] = new ManyFacet(keys);
        return this;
    }

    public ListSpec<T> Facet<TKey>(string field, Expression<Func<T, TKey>> key)
    {
        _facets[field] = new KeyFacet<TKey>(key);
        return this;
    }

    /// <summary>Errors for fields the list does not support (keyed "sort", "f.&lt;field&gt;" or "facets"), or null.</summary>
    public Error? Validate(ListRequest request)
    {
        var errors = new Dictionary<string, string[]>();
        if (request.Sort.Where(s => !_sorts.ContainsKey(s.Field)).Select(s => s.Field).ToList() is { Count: > 0 } badSorts)
        {
            errors["sort"] = [$"Cannot sort by {string.Join(", ", badSorts)}. Sortable: {Names(_sorts.Keys)}."];
        }

        foreach (var field in request.Filters.Keys.Where(f => !_filters.ContainsKey(f) && Prefixed(f) is null).Concat(request.Ranges.Keys.Where(f => !_ranges.ContainsKey(f))))
        {
            errors[$"f.{field}"] = [$"Cannot filter by {field}. Filterable: {Names(FilterFields)}."];
        }

        if (request.Facets.Where(f => !_facets.ContainsKey(f)).ToList() is { Count: > 0 } badFacets)
        {
            errors["facets"] = [$"No facet {string.Join(", ", badFacets)}. Available: {Names(_facets.Keys)}."];
        }

        return errors.Count == 0 ? null : Error.Validation("List.InvalidQuery", "The list query uses unsupported fields.", errors);
    }

    /// <summary>Applies search and filters (optionally leaving one field's filter out, for its own facet).</summary>
    public IQueryable<T> ApplyFilters(IQueryable<T> query, ListRequest request, string? exceptField = null)
    {
        if (_search is not null && !string.IsNullOrWhiteSpace(request.Search))
        {
            query = _search(query, request.Search.Trim());
        }

        foreach (var (field, values) in request.Filters)
        {
            if (values.Count == 0 || string.Equals(field, exceptField, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (_filters.TryGetValue(field, out var filter))
            {
                query = filter(query, values);
            }
            else if (Prefixed(field) is { } prefixed)
            {
                query = prefixed.Filter(query, field[prefixed.Prefix.Length..], values);
            }
        }

        foreach (var (field, range) in request.Ranges)
        {
            if (!string.Equals(field, exceptField, StringComparison.OrdinalIgnoreCase) && _ranges.TryGetValue(field, out var apply))
            {
                query = apply(query, range);
            }
        }

        return query;
    }

    /// <summary>Requested sort keys, then the default ones not already used (stable paging).</summary>
    public IQueryable<T> ApplySort(IQueryable<T> query, ListRequest request)
    {
        var first = true;
        foreach (var term in request.Sort.Concat(_defaultSort.Where(d => !request.Sort.Any(s => string.Equals(s.Field, d.Field, StringComparison.OrdinalIgnoreCase)))))
        {
            if (_sorts.TryGetValue(term.Field, out var sort))
            {
                query = sort(query, term.Descending, first);
                first = false;
            }
        }

        return query;
    }

    public IFacet GetFacet(string field) => _facets[field];

    private (string Prefix, Func<IQueryable<T>, string, IReadOnlyList<string>, IQueryable<T>> Filter)? Prefixed(string field) =>
        _prefixFilters.FirstOrDefault(p => field.StartsWith(p.Key, StringComparison.OrdinalIgnoreCase) && field.Length > p.Key.Length) is { Key: not null } match
            ? (match.Key, match.Value)
            : null;

    /// <summary>A facet: groups a query by a key and counts each group (run by the executor in SQL or in memory).</summary>
    public interface IFacet
    {
        IQueryable<FacetRow> Group(IQueryable<T> query);
    }

    private sealed class ManyFacet(Expression<Func<T, IEnumerable<string>>> keys) : IFacet
    {
        public IQueryable<FacetRow> Group(IQueryable<T> query) =>
            query.SelectMany(keys).GroupBy(k => k).Select(g => new FacetRow { Key = g.Key, Count = g.Count() });
    }

    private sealed class KeyFacet<TKey>(Expression<Func<T, TKey>> key) : IFacet
    {
        public IQueryable<FacetRow> Group(IQueryable<T> query) =>
            query.GroupBy(key).Select(g => new FacetRow { Key = g.Key, Count = g.Count() });
    }

    private static Expression<Func<T, bool>> In(Expression<Func<T, string?>> key, IReadOnlyList<string> values)
    {
        var list = values.Where(v => !string.IsNullOrWhiteSpace(v)).Select(v => v.Trim()).ToList();
        var body = Expression.Call(Expression.Constant(list), typeof(List<string>).GetMethod(nameof(List<string>.Contains))!, key.Body);
        return Expression.Lambda<Func<T, bool>>(body, key.Parameters);
    }

    private static Expression<Func<T, bool>> Compare<TValue>(Expression<Func<T, TValue>> key, TValue value, ExpressionType type) =>
        Expression.Lambda<Func<T, bool>>(Expression.MakeBinary(type, key.Body, Expression.Constant(value, typeof(TValue))), key.Parameters);

    private static DateTimeOffset? ParseDate(string? text, bool endOfDay)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        if (DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day))
        {
            var start = new DateTimeOffset(day.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
            return endOfDay ? start.AddDays(1).AddTicks(-1) : start;
        }

        return DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var at) ? at : null;
    }

    private static string Names(IEnumerable<string> names) => names.Any() ? string.Join(", ", names.Order(StringComparer.Ordinal)) : "none";
}

/// <summary>Runs a list query: EF Core sources asynchronously in SQL, other sources in memory.</summary>
/// <summary>One facet group: the key (any type) and its count.</summary>
public sealed class FacetRow
{
    public object? Key { get; init; }

    public int Count { get; init; }

    public FacetCount ToCount() => new(Key switch
    {
        null => string.Empty,
        bool b => b ? "true" : "false",
        IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
        _ => Key.ToString() ?? string.Empty,
    }, Count);
}

public interface IListExecutor
{
    Task<Result<ListPage<T>>> ExecuteAsync<T>(IQueryable<T> source, ListSpec<T> spec, ListRequest request, CancellationToken cancellationToken);

    /// <summary>As above, but only the page's rows are projected (e.g. list columns of a large entity), in SQL when possible.</summary>
    Task<Result<ListPage<TOut>>> ExecuteAsync<T, TOut>(IQueryable<T> source, ListSpec<T> spec, ListRequest request,
        System.Linq.Expressions.Expression<Func<T, TOut>> projection, CancellationToken cancellationToken);
}
