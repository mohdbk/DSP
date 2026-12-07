using Dsp.Platform.Application.Lists;
using Dsp.Catalog.Domain.Search;
using Dsp.Platform.Domain.Text;
using Dsp.Catalog.Application.Abstractions;
using Dsp.Catalog.Domain.Services;
using Dsp.Platform.Application.Messaging;
using Dsp.Platform.Domain;
using Dsp.Platform.Domain.Localization;
using Dsp.Platform.Domain.Text;

namespace Dsp.Catalog.Application.Services;

public sealed record ListPublicServicesQuery(ListRequest List) : IQuery<ListPage<ServiceSummaryDto>>;

/// <summary>Sortable / filterable fields of service lists. Names sort in the request's language.</summary>
public static class ServiceLists
{
    public static string Language(LanguageSettings languages) =>
        System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName is { Length: 2 } lang && languages.Supported.Any(l => l.Code == lang) ? lang : languages.Default;

    public static ListSpec<ServiceSummaryDto> Public(LanguageSettings languages)
    {
        var lang = Language(languages);
        return new ListSpec<ServiceSummaryDto>()
            .Sort("name", s => s.Name.Get(lang, languages.Fallbacks))
            .Sort("popularity", s => s.IsMostRequested ? 0 : 1)
            .Sort("updatedAt", s => s.UpdatedAt)
            .DefaultSort("popularity", "name")
            .FilterIn("topic", s => s.Topic.Slug)
            .Filter("audience", (q, values) => q.Where(s => s.Audiences.Any(a => values.Contains(a))))
            .FilterIn("applicationMode", s => s.ApplicationMode)
            .FilterBool("isMostRequested", s => s.IsMostRequested)
            .FilterIn("slug", s => s.Slug)
            .FilterIn("code", s => s.Code)
            .Facet("topic", s => s.Topic.Slug)
            .FacetMany("audience", s => s.Audiences)
            .Facet("applicationMode", s => s.ApplicationMode);
    }
}

internal sealed class ListPublicServicesHandler(IServiceRepository services, ITopicRepository topics, ISearchSynonymRepository synonyms, LanguageSettings languages, IListExecutor lists)
    : IQueryHandler<ListPublicServicesQuery, ListPage<ServiceSummaryDto>>
{
    public async Task<Result<ListPage<ServiceSummaryDto>>> Handle(ListPublicServicesQuery query, CancellationToken cancellationToken)
    {
        // Search in SQL (with synonyms and spacing variants); sorting, filters, facets and paging run on the summaries.
        var text = SearchNormalizer.Normalize(query.List.Search);
        IReadOnlyList<IReadOnlyList<string>> groups = [];
        string? compact = null;
        if (text.Length > 0)
        {
            var all = await synonyms.ListAsync(cancellationToken);
            groups = [.. text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(6).Select(word => SearchSynonym.Expand(word, all))];
            compact = text.Replace(" ", string.Empty, StringComparison.Ordinal);
        }

        var topicMap = (await topics.ListAsync(cancellationToken)).ToDictionary(t => t.Slug);
        var found = (await services.ListPublicAsync(groups, compact, cancellationToken)).Select(s => s.ToSummary(topicMap)).ToList();
        return await lists.ExecuteAsync(found.AsQueryable(), ServiceLists.Public(languages), query.List with { Search = null }, cancellationToken);
    }
}

public sealed record GetPublishedServiceQuery(string IdOrSlug) : IQuery<PublishedServiceDto>;

internal sealed class GetPublishedServiceHandler(IServiceRepository services) : IQueryHandler<GetPublishedServiceQuery, PublishedServiceDto>
{
    public async Task<Result<PublishedServiceDto>> Handle(GetPublishedServiceQuery query, CancellationToken cancellationToken)
    {
        var service = Guid.TryParse(query.IdOrSlug, out var id)
            ? await services.GetAsync(id, cancellationToken)
            : await services.GetBySlugAsync(query.IdOrSlug.ToLowerInvariant(), cancellationToken)
              ?? await services.GetByCodeAsync(query.IdOrSlug.ToUpperInvariant(), cancellationToken); // e.g. an entity type's registration service code

        // Inactive services stay readable by id (applications in flight reference them) but are hidden from listings.
        return service?.Published is null ? CatalogErrors.NotFound(query.IdOrSlug) : service.ToPublished();
    }
}

public sealed record ListTopicsQuery(ListRequest List) : IQuery<ListPage<TopicDto>>;

internal sealed class ListTopicsHandler(ITopicRepository topics, IServiceRepository services, LanguageSettings languages, IListExecutor lists) : IQueryHandler<ListTopicsQuery, ListPage<TopicDto>>
{
    public async Task<Result<ListPage<TopicDto>>> Handle(ListTopicsQuery query, CancellationToken cancellationToken)
    {
        var lang = ServiceLists.Language(languages);
        var spec = new ListSpec<TopicDto>()
            .Search((q, text) => q.Where(t => t.Slug.Contains(text, StringComparison.OrdinalIgnoreCase) || t.Name.Values.Values.Any(v => v.Contains(text, StringComparison.OrdinalIgnoreCase))))
            .Sort("order", t => t.Order)
            .Sort("name", t => t.Name.Get(lang, languages.Fallbacks))
            .Sort("serviceCount", t => t.ServiceCount)
            .DefaultSort("order")
            .FilterBool("hasServices", t => t.ServiceCount > 0);
        var counts = await services.CountPublicByTopicAsync(cancellationToken);
        var rows = (await topics.ListAsync(cancellationToken)).Select(t => new TopicDto(t.Slug, t.Name, t.Icon, t.Order, counts.GetValueOrDefault(t.Slug))).ToList();
        return await lists.ExecuteAsync(rows.AsQueryable(), spec, query.List, cancellationToken);
    }
}
