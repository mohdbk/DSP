using System.Globalization;
using Dsp.Platform.Application.Lists;
using Microsoft.AspNetCore.Http;

namespace Dsp.Platform.Web.Lists;

/// <summary>
/// Parses the platform's list query string: <c>q, sort=a,-b, page, pageSize, f.&lt;field&gt;=v (repeatable),
/// f.&lt;field&gt;.from / .to, facets=a,b</c>. Bind it in an endpoint with a <see cref="ListQuery"/> parameter.
/// </summary>
public static class ListQueryString
{
    public static ListRequest Parse(IQueryCollection query)
    {
        var sort = Split(query["sort"])
            .Select(s => s.StartsWith('-') ? new SortTerm(s[1..], true) : new SortTerm(s.TrimStart('+'), false))
            .Where(s => s.Field.Length > 0)
            .ToList();
        var filters = new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase);
        var ranges = new Dictionary<string, RangeFilter>(StringComparer.OrdinalIgnoreCase);
        foreach (var (key, values) in query)
        {
            if (!key.StartsWith("f.", StringComparison.OrdinalIgnoreCase) || key.Length <= 2)
            {
                continue;
            }

            var name = key[2..];
            if (name.EndsWith(".from", StringComparison.OrdinalIgnoreCase) || name.EndsWith(".to", StringComparison.OrdinalIgnoreCase))
            {
                var isFrom = name.EndsWith(".from", StringComparison.OrdinalIgnoreCase);
                var field = name[..name.LastIndexOf('.')];
                var current = ranges.GetValueOrDefault(field) ?? new RangeFilter(null, null);
                ranges[field] = isFrom ? current with { From = values.ToString() } : current with { To = values.ToString() };
                continue;
            }

            var list = values.SelectMany(v => (v ?? string.Empty).Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)).ToList();
            if (list.Count > 0)
            {
                filters[name] = list;
            }
        }

        return new ListRequest(
            string.IsNullOrWhiteSpace(query["q"]) ? null : query["q"].ToString().Trim(),
            sort,
            int.TryParse(query["page"], NumberStyles.Integer, CultureInfo.InvariantCulture, out var page) ? page : 1,
            int.TryParse(query["pageSize"], NumberStyles.Integer, CultureInfo.InvariantCulture, out var size) ? size : ListRequest.DefaultPageSize,
            filters,
            ranges,
            [.. Split(query["facets"])]);
    }

    private static IEnumerable<string> Split(Microsoft.Extensions.Primitives.StringValues values) =>
        values.SelectMany(v => (v ?? string.Empty).Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries));
}

/// <summary>Endpoint parameter that binds the list query string: <c>(ListQuery list, …) =&gt; … list.Request …</c>.</summary>
public sealed class ListQuery
{
    private ListQuery(ListRequest request) => Request = request;

    public ListRequest Request { get; }

    public static ValueTask<ListQuery?> BindAsync(HttpContext context) => ValueTask.FromResult<ListQuery?>(new(ListQueryString.Parse(context.Request.Query)));
}

/// <summary>Endpoint helpers for lists.</summary>
public static class ListResults
{
    /// <summary>
    /// Runs a list query over a handler's complete (small) result on the server: search, filters, sort, paging and facets
    /// per <paramref name="spec"/>, answered in the platform's list shape.
    /// </summary>
    public static async Task<IResult> ToListHttpAsync<T>(this Task<Dsp.Platform.Domain.Result<IReadOnlyList<T>>> handled, ListSpec<T> spec, ListQuery list,
        IListExecutor lists, CancellationToken cancellationToken)
    {
        var result = await handled;
        if (result.IsFailure)
        {
            return Dsp.Platform.Web.Endpoints.ResultExtensions.ToHttp(Dsp.Platform.Domain.Result.Failure(result.Error));
        }

        return Dsp.Platform.Web.Endpoints.ResultExtensions.ToHttp(await lists.ExecuteAsync(result.Value.AsQueryable(), spec, list.Request, cancellationToken));
    }
}
