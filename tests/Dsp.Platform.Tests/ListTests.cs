using Dsp.Platform.Application.Lists;
using Dsp.Platform.Web.Lists;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Primitives;

namespace Dsp.Platform.Tests;

public class ListTests
{
    private enum State { Open, Closed }

    private sealed record Row(string Name, State State, string Queue, DateTimeOffset? Due, decimal Fee);

    private static readonly DateTimeOffset Day = new(2026, 12, 5, 8, 0, 0, TimeSpan.Zero);

    private static readonly Row[] Rows =
    [
        new("Alpha", State.Open, "legal", Day, 100),
        new("bravo", State.Open, "finance", Day.AddDays(1), 50),
        new("Charlie", State.Closed, "legal", null, 0),
        new("Delta", State.Open, "legal", Day.AddDays(-1), 750),
    ];

    private static ListSpec<Row> Spec() => new ListSpec<Row>()
        .Search((q, text) => q.Where(r => r.Name.Contains(text, StringComparison.OrdinalIgnoreCase)))
        .Sort("name", r => r.Name.ToLower())
        .Sort("due", r => r.Due)
        .Sort("fee", r => r.Fee)
        .FilterEnum("state", (Row r) => r.State)
        .FilterIn("queue", r => r.Queue)
        .RangeDate("due", r => r.Due)
        .RangeNumber("fee", r => (decimal?)r.Fee)
        .Facet("queue", r => r.Queue)
        .Facet("state", r => r.State)
        .DefaultSort("name");

    private static ListRequest Parse(string query) => ListQueryString.Parse(new QueryCollection(
        Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(query).ToDictionary(kv => kv.Key, kv => kv.Value)));

    private static async Task<ListPage<Row>> Run(string query)
    {
        var result = await new Dsp.Platform.Infrastructure.Lists.ListExecutor().ExecuteAsync(Rows.AsQueryable(), Spec(), Parse(query), CancellationToken.None);
        Assert.True(result.IsSuccess, result.IsFailure ? string.Join("; ", result.Error.Details?.SelectMany(e => e.Value) ?? []) : null);
        return result.Value;
    }

    [Fact]
    public async Task Filters_sort_page_and_facets()
    {
        var page = await Run("f.state=open&f.queue=legal,finance&sort=-fee&pageSize=2&facets=queue,state");
        Assert.Equal(["Delta", "Alpha"], page.Items.Select(r => r.Name));
        Assert.Equal((3, 2, 1), (page.TotalCount, page.PageSize, page.Page));
        // Each facet ignores its own filter: queue counts are over open rows, state counts over legal/finance rows.
        Assert.Equal([new FacetCount("legal", 2), new FacetCount("finance", 1)], page.Facets!["queue"]);
        Assert.Equal([new FacetCount("Open", 3), new FacetCount("Closed", 1)], page.Facets!["state"]);
    }

    [Fact]
    public async Task Search_ranges_default_sort_and_paging_past_the_end()
    {
        Assert.Equal(["Alpha", "bravo", "Charlie"], (await Run("q=a&f.fee.to=100&sort=name")).Items.Select(r => r.Name));
        Assert.Equal(["Alpha", "bravo"], (await Run("f.due.from=2026-12-05&f.due.to=2026-12-06")).Items.Select(r => r.Name));
        Assert.Equal(["Alpha", "bravo", "Charlie", "Delta"], (await Run("")).Items.Select(r => r.Name)); // default: name, case-insensitive
        Assert.Empty((await Run("page=9")).Items);
        Assert.Equal(100, (await Run("pageSize=1000")).PageSize);
    }

    [Fact]
    public async Task Unknown_fields_are_refused_with_the_allowed_ones()
    {
        var result = await new Dsp.Platform.Infrastructure.Lists.ListExecutor().ExecuteAsync(Rows.AsQueryable(), Spec(), Parse("sort=colour&f.size=1&facets=fee"), CancellationToken.None);
        Assert.True(result.IsFailure);
        var errors = result.Error.Details!;
        Assert.Contains("Sortable: due, fee, name", errors["sort"][0]);
        Assert.Contains("f.size", errors.Keys);
        Assert.Contains("facets", errors.Keys);
    }
}
