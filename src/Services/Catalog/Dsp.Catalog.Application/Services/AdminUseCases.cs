using Dsp.Platform.Application.Lists;
using Dsp.Catalog.Domain.Search;
using System.Text.Json;
using Dsp.Catalog.Application.Abstractions;
using Dsp.Catalog.Application.Workflows;
using Dsp.Catalog.Domain.Services;
using Dsp.Contracts.Catalog;
using Dsp.Platform.Application.Abstractions;
using Dsp.Platform.Application.Messaging;
using Dsp.Platform.Domain;
using Dsp.Platform.Domain.Localization;

namespace Dsp.Catalog.Application.Services;

// ---------- Queries ----------

public sealed record ListAdminServicesQuery(ListRequest List) : IQuery<ListPage<AdminServiceSummaryDto>>;

internal sealed class ListAdminServicesHandler(IServiceRepository services, ITopicRepository topics, LanguageSettings languages, IListExecutor lists)
    : IQueryHandler<ListAdminServicesQuery, ListPage<AdminServiceSummaryDto>>
{
    public async Task<Result<ListPage<AdminServiceSummaryDto>>> Handle(ListAdminServicesQuery query, CancellationToken cancellationToken)
    {
        var lang = ServiceLists.Language(languages);
        var spec = new ListSpec<AdminServiceSummaryDto>()
            .Search((q, text) => q.Where(s => s.Code.Contains(text, StringComparison.OrdinalIgnoreCase) || s.Slug.Contains(text, StringComparison.OrdinalIgnoreCase)
                || s.Name.Values.Values.Any(v => v.Contains(text, StringComparison.OrdinalIgnoreCase))))
            .Sort("name", s => s.Name.Get(lang, languages.Fallbacks))
            .Sort("code", s => s.Code)
            .Sort("updatedAt", s => s.UpdatedAt)
            .Sort("topic", s => s.Topic.Name.Get(lang, languages.Fallbacks))
            .DefaultSort("name")
            .FilterIn("topic", s => s.Topic.Slug)
            .FilterBool("isActive", s => s.IsActive)
            .FilterBool("isHidden", s => s.IsHidden)
            .FilterBool("hasDraft", s => s.DraftVersion != null)
            .FilterBool("published", s => s.PublishedVersion != null)
            .Facet("topic", s => s.Topic.Slug)
            .Facet("isActive", s => s.IsActive);
        var topicMap = (await topics.ListAsync(cancellationToken)).ToDictionary(t => t.Slug);
        var rows = (await services.ListAllAsync(cancellationToken)).Select(s => s.ToAdminSummary(topicMap)).ToList();
        return await lists.ExecuteAsync(rows.AsQueryable(), spec, query.List, cancellationToken);
    }
}

public sealed record GetAdminServiceQuery(Guid Id) : IQuery<AdminServiceDto>;

internal sealed class GetAdminServiceHandler(IServiceRepository services) : IQueryHandler<GetAdminServiceQuery, AdminServiceDto>
{
    public async Task<Result<AdminServiceDto>> Handle(GetAdminServiceQuery query, CancellationToken cancellationToken) =>
        await services.GetAsync(query.Id, cancellationToken) is { } s ? s.ToAdmin() : CatalogErrors.NotFound(query.Id.ToString());
}

public sealed record GetServiceVersionQuery(Guid Id, int Version) : IQuery<ServiceVersionDto>;

internal sealed class GetServiceVersionHandler(IServiceRepository services) : IQueryHandler<GetServiceVersionQuery, ServiceVersionDto>
{
    public async Task<Result<ServiceVersionDto>> Handle(GetServiceVersionQuery query, CancellationToken cancellationToken)
    {
        var service = await services.GetAsync(query.Id, cancellationToken);
        if (service is null)
        {
            return CatalogErrors.NotFound(query.Id.ToString());
        }

        var version = service.Versions.SingleOrDefault(v => v.Version == query.Version);
        return version is null ? CatalogErrors.VersionNotFound(query.Version) : version.ToDto(includeDocument: true);
    }
}

// ---------- Commands ----------

/// <summary>Validates a raw document: JSON shape, topic exists, form schema is a valid JSON Schema, code/slug unique.</summary>
internal sealed class DocumentValidator(IServiceRepository services, ITopicRepository topics, IJsonSchemaChecker schemaChecker, LanguageSettings languages, IReferenceLists referenceLists, ICurrencies currencies)
{
    /// <summary>Document fields that hold codes of a reference list.</summary>
    private static readonly (string Field, string List, string What)[] ListFields =
    [
        ("applicantTypes", "applicant-types", "applicant type"),
        ("channels", "application-channels", "channel"),
    ];

    public async Task<Result<ServiceDocument>> ValidateAsync(JsonElement raw, Guid? serviceId, CancellationToken cancellationToken)
    {
        var parsed = ServiceDocument.Parse(raw.GetRawText(), ContentLanguages.From(languages));
        if (parsed.IsFailure)
        {
            return parsed;
        }

        var h = parsed.Value.Header;
        if (await topics.GetAsync(h.Topic, cancellationToken) is null)
        {
            return CatalogErrors.UnknownTopic(h.Topic);
        }

        var listErrors = new Dictionary<string, string[]>();
        foreach (var (field, list, what) in ListFields)
        {
            if (!raw.TryGetProperty(field, out var values) || values.ValueKind != JsonValueKind.Array
                || await referenceLists.ActiveCodesAsync(list, cancellationToken) is not { } known)
            {
                continue; // a list that does not exist (yet) checks nothing
            }

            var unknown = values.EnumerateArray().Select(v => v.ValueKind == JsonValueKind.String ? v.GetString()! : v.GetRawText()).Where(c => !known.Contains(c)).ToList();
            if (unknown.Count > 0)
            {
                listErrors[field] = [$"Not an active {what} in the \"{list}\" reference list: {string.Join(", ", unknown)}."];
            }
        }

        // A paid fee needs an enabled currency (Administration → Languages and translations → Currencies).
        if (h.FeeType != FeeType.None && await currencies.GetAsync(cancellationToken) is { } money)
        {
            if (h.Currency.Length == 0)
            {
                listErrors["fees/summary/currency"] = ["Choose the currency of the fee."];
            }
            else if (!money.Enabled.Contains(h.Currency))
            {
                listErrors["fees/summary/currency"] = [$"{h.Currency} is not an enabled currency. Enabled: {string.Join(", ", money.Enabled.Order(StringComparer.Ordinal))}."];
            }
        }

        if (listErrors.Count > 0)
        {
            return Error.Validation("Catalog.UnknownListCodes", "Some values are not in their reference list.", listErrors);
        }

        if (h.FormSchemaJson is not null && await schemaChecker.CheckSchemaAsync(h.FormSchemaJson, cancellationToken) is { IsFailure: true } bad)
        {
            return bad.Error;
        }

        if (await services.CodeOrSlugTakenAsync(h.Code, h.Slug, serviceId, cancellationToken))
        {
            return CatalogErrors.DuplicateCode($"{h.Code} / {h.Slug}");
        }

        return parsed;
    }
}

public sealed record CreateServiceCommand(JsonElement Document) : ICommand<AdminServiceDto>;

internal sealed class CreateServiceHandler(IServiceRepository services, DocumentValidator validator, ICurrentUser user, IUnitOfWork uow, TimeProvider clock)
    : ICommandHandler<CreateServiceCommand, AdminServiceDto>
{
    public async Task<Result<AdminServiceDto>> Handle(CreateServiceCommand command, CancellationToken cancellationToken)
    {
        var document = await validator.ValidateAsync(command.Document, null, cancellationToken);
        if (document.IsFailure)
        {
            return document.Error;
        }

        var service = CatalogService.Create(document.Value, user.UserId, clock.GetUtcNow());
        services.Add(service);
        await uow.SaveChangesAsync(cancellationToken);
        return service.ToAdmin();
    }
}

public sealed record SaveDraftCommand(Guid Id, JsonElement Document) : ICommand<AdminServiceDto>;

internal sealed class SaveDraftHandler(IServiceRepository services, DocumentValidator validator, ICurrentUser user, IUnitOfWork uow, TimeProvider clock)
    : ICommandHandler<SaveDraftCommand, AdminServiceDto>
{
    public async Task<Result<AdminServiceDto>> Handle(SaveDraftCommand command, CancellationToken cancellationToken)
    {
        var service = await services.GetAsync(command.Id, cancellationToken);
        if (service is null)
        {
            return CatalogErrors.NotFound(command.Id.ToString());
        }

        var document = await validator.ValidateAsync(command.Document, service.Id, cancellationToken);
        if (document.IsFailure)
        {
            return document.Error;
        }

        var saved = service.SaveDraft(document.Value, user.UserId, clock.GetUtcNow());
        if (saved.IsFailure)
        {
            return saved.Error;
        }

        await uow.SaveChangesAsync(cancellationToken);
        return service.ToAdmin();
    }
}

public enum ServiceAction
{
    DiscardDraft,
    Publish,
    Activate,
    Deactivate,
}

public sealed record ServiceActionCommand(Guid Id, ServiceAction Action) : ICommand<AdminServiceDto>;

/// <summary>Publishing or activating a service requires its workflow to be available (platform, or an active published process).</summary>
internal sealed class ServiceActionHandler(IServiceRepository services, WorkflowAvailability workflows, ICurrentUser user, IUnitOfWork uow, TimeProvider clock)
    : ICommandHandler<ServiceActionCommand, AdminServiceDto>
{
    public async Task<Result<AdminServiceDto>> Handle(ServiceActionCommand command, CancellationToken cancellationToken)
    {
        var service = await services.GetAsync(command.Id, cancellationToken);
        if (service is null)
        {
            return CatalogErrors.NotFound(command.Id.ToString());
        }

        var document = command.Action switch
        {
            ServiceAction.Publish => service.Draft?.Document,
            ServiceAction.Activate => service.Published?.Document,
            _ => null,
        };
        if (document is not null && await workflows.CheckAsync(document, cancellationToken) is { IsFailure: true } unavailable)
        {
            return unavailable.Error;
        }

        if (command.Action == ServiceAction.Publish && document is not null && ServiceContent.PublishProblems(document.Json) is { Count: > 0 } problems)
        {
            return Error.Validation("Catalog.UnstructuredContent", "Some fields hold long text where a short value is expected.", problems.ToDictionary(p => p.Key, p => p.Value));
        }

        var now = clock.GetUtcNow();
        var result = command.Action switch
        {
            ServiceAction.DiscardDraft => service.DiscardDraft(user.UserId, now),
            ServiceAction.Publish => service.Publish(user.UserId, now),
            ServiceAction.Activate => Do(() => service.Activate(user.UserId, now)),
            ServiceAction.Deactivate => Do(() => service.Deactivate(user.UserId, now)),
            _ => throw new ArgumentOutOfRangeException(nameof(command)),
        };

        if (result.IsFailure)
        {
            return result.Error;
        }

        await uow.SaveChangesAsync(cancellationToken);
        return service.ToAdmin();

        static Result Do(Action action)
        {
            action();
            return Result.Success();
        }
    }
}

internal sealed class PublishServicePublished(IServiceRepository services, IEventBus bus) : IDomainEventHandler<ServicePublishedDomainEvent>
{
    public async Task Handle(ServicePublishedDomainEvent e, CancellationToken cancellationToken)
    {
        var s = (await services.GetAsync(e.ServiceId, cancellationToken))!;
        await bus.PublishAsync(new ServicePublished(s.Id, e.Version, s.Code, s.Slug, e.OccurredAt), cancellationToken);
    }
}

// ---------- Search synonyms ----------

public sealed record SynonymDto(string Term, IReadOnlyList<string> Alternatives, DateTimeOffset UpdatedAt, string UpdatedBy);

public sealed record ListSynonymsQuery(ListRequest List) : IQuery<ListPage<SynonymDto>>;

internal sealed class ListSynonymsHandler(ISearchSynonymRepository synonyms, IListExecutor lists) : IQueryHandler<ListSynonymsQuery, ListPage<SynonymDto>>
{
    private static readonly ListSpec<SynonymDto> Spec = new ListSpec<SynonymDto>()
        .Search((q, text) => q.Where(s => s.Term.Contains(text, StringComparison.OrdinalIgnoreCase) || s.Alternatives.Any(a => a.Contains(text, StringComparison.OrdinalIgnoreCase))))
        .Sort("term", s => s.Term)
        .Sort("updatedAt", s => s.UpdatedAt)
        .DefaultSort("term");

    public async Task<Result<ListPage<SynonymDto>>> Handle(ListSynonymsQuery query, CancellationToken cancellationToken) =>
        await lists.ExecuteAsync((await synonyms.ListAsync(cancellationToken)).Select(s => new SynonymDto(s.Id, s.Alternatives, s.UpdatedAt, s.UpdatedBy)).AsQueryable(),
            Spec, query.List, cancellationToken);
}

public sealed record SaveSynonymCommand(string Term, IReadOnlyList<string> Alternatives) : ICommand<SynonymDto>;

internal sealed class SaveSynonymHandler(ISearchSynonymRepository synonyms, ICurrentUser user, IUnitOfWork uow, TimeProvider clock) : ICommandHandler<SaveSynonymCommand, SynonymDto>
{
    public async Task<Result<SynonymDto>> Handle(SaveSynonymCommand c, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var key = Dsp.Platform.Domain.Text.SearchNormalizer.Normalize(c.Term);
        SearchSynonym synonym;
        if (await synonyms.GetAsync(key, cancellationToken) is { } existing)
        {
            var updated = existing.Update(c.Alternatives ?? [], user.UserId, now);
            if (updated.IsFailure)
            {
                return updated.Error;
            }

            synonym = existing;
        }
        else
        {
            var created = SearchSynonym.Create(c.Term, c.Alternatives ?? [], user.UserId, now);
            if (created.IsFailure)
            {
                return created.Error;
            }

            synonym = created.Value;
            synonyms.Add(synonym);
        }

        await uow.SaveChangesAsync(cancellationToken);
        return new SynonymDto(synonym.Id, synonym.Alternatives, synonym.UpdatedAt, synonym.UpdatedBy);
    }
}

public sealed record DeleteSynonymCommand(string Term) : ICommand<Unit>;

internal sealed class DeleteSynonymHandler(ISearchSynonymRepository synonyms, IUnitOfWork uow) : ICommandHandler<DeleteSynonymCommand, Unit>
{
    public async Task<Result<Unit>> Handle(DeleteSynonymCommand c, CancellationToken cancellationToken)
    {
        if (await synonyms.GetAsync(Dsp.Platform.Domain.Text.SearchNormalizer.Normalize(c.Term), cancellationToken) is { } synonym)
        {
            synonyms.Remove(synonym);
            await uow.SaveChangesAsync(cancellationToken);
        }

        return Unit.Value;
    }
}
