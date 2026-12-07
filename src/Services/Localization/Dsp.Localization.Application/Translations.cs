using Dsp.Platform.Application.Lists;
using Dsp.Contracts.Localization;
using Dsp.Localization.Domain.Translations;
using Dsp.Platform.Application.Abstractions;
using Dsp.Platform.Application.Messaging;
using Dsp.Platform.Domain;
using Dsp.Platform.Domain.Localization;

namespace Dsp.Localization.Application;

public sealed record GetResourceQuery(string Namespace, string Language) : IQuery<ResourceDto>;

internal sealed class GetResourceHandler(ITranslationRepository translations) : IQueryHandler<GetResourceQuery, ResourceDto>
{
    public async Task<Result<ResourceDto>> Handle(GetResourceQuery query, CancellationToken cancellationToken)
    {
        var language = query.Language.ToLowerInvariant();
        var values = (await translations.ListNamespaceAsync(query.Namespace.ToLowerInvariant(), cancellationToken))
            .Where(e => e.Values.Values.ContainsKey(language))
            .ToDictionary(e => e.Key, e => e.Values.Values[language], StringComparer.Ordinal);
        return new ResourceDto(values, ResourceFormat.ETag(values));
    }
}

public sealed record SearchTranslationsQuery(ListRequest List) : IQuery<ListPage<TranslationDto>>;

internal sealed class SearchTranslationsHandler(ITranslationRepository translations, IListExecutor lists) : IQueryHandler<SearchTranslationsQuery, ListPage<TranslationDto>>
{
    public async Task<Result<ListPage<TranslationDto>>> Handle(SearchTranslationsQuery query, CancellationToken cancellationToken)
    {
        var (items, _) = await translations.SearchAsync(null, null, null, 1, int.MaxValue, cancellationToken);
        return await lists.ExecuteAsync(items.Select(i => i.ToDto()).ToList().AsQueryable(), LocalizationLists.Translations, query.List, cancellationToken);
    }
}

public sealed record SaveTranslationCommand(string Namespace, string Key, LocalizedText Values) : ICommand<TranslationDto>;

internal sealed class SaveTranslationHandler(ITranslationRepository translations, LanguageSettings languages, ICurrentUser user, IEventBus bus, IUnitOfWork uow, TimeProvider clock)
    : ICommandHandler<SaveTranslationCommand, TranslationDto>
{
    public async Task<Result<TranslationDto>> Handle(SaveTranslationCommand c, CancellationToken cancellationToken)
    {
        var unknown = c.Values.Values.Keys.Where(k => !languages.IsSupported(k)).ToList();
        if (unknown.Count > 0)
        {
            return TranslationErrors.Invalid("values", TranslationMessages.UnknownLanguages(string.Join(", ", unknown)));
        }

        var now = clock.GetUtcNow();
        var entry = await translations.GetAsync(c.Namespace, c.Key, cancellationToken);
        if (entry is null)
        {
            var created = TranslationEntry.Create(c.Namespace, c.Key, c.Values, user.UserId, now);
            if (created.IsFailure)
            {
                return created.Error;
            }

            entry = created.Value;
            translations.Add(entry);
        }
        else
        {
            entry.SetValues(c.Values, user.UserId, now);
        }

        await bus.PublishAsync(new TranslationsChanged(c.Namespace, now), cancellationToken);
        await uow.SaveChangesAsync(cancellationToken);
        return entry.ToDto();
    }
}

public sealed record DeleteTranslationCommand(string Namespace, string Key) : ICommand<Unit>;

internal sealed class DeleteTranslationHandler(ITranslationRepository translations, IEventBus bus, IUnitOfWork uow, TimeProvider clock)
    : ICommandHandler<DeleteTranslationCommand, Unit>
{
    public async Task<Result<Unit>> Handle(DeleteTranslationCommand c, CancellationToken cancellationToken)
    {
        var entry = await translations.GetAsync(c.Namespace, c.Key, cancellationToken);
        if (entry is null)
        {
            return TranslationErrors.NotFound(c.Namespace, c.Key);
        }

        translations.Remove(entry);
        await bus.PublishAsync(new TranslationsChanged(c.Namespace, clock.GetUtcNow()), cancellationToken);
        await uow.SaveChangesAsync(cancellationToken);
        return Unit.Value;
    }
}

/// <summary>Upserts a flat { key: text } file for one namespace + language (overwrites that language's text for the keys given).</summary>
public sealed record ImportTranslationsCommand(string Namespace, string Language, IReadOnlyDictionary<string, string> Values) : ICommand<ImportResult>;

internal sealed class ImportTranslationsHandler(ITranslationRepository translations, LanguageSettings languages, ICurrentUser user, IEventBus bus, IUnitOfWork uow, TimeProvider clock)
    : ICommandHandler<ImportTranslationsCommand, ImportResult>
{
    public async Task<Result<ImportResult>> Handle(ImportTranslationsCommand c, CancellationToken cancellationToken)
    {
        var language = c.Language.ToLowerInvariant();
        if (!languages.IsSupported(language))
        {
            return TranslationErrors.Invalid("language", TranslationMessages.LanguageOff(language));
        }

        var now = clock.GetUtcNow();
        var existing = (await translations.ListNamespaceAsync(c.Namespace, cancellationToken)).ToDictionary(e => e.Key, StringComparer.Ordinal);
        int added = 0, updated = 0, unchanged = 0;

        foreach (var (key, text) in c.Values)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                unchanged++;
                continue;
            }

            if (existing.TryGetValue(key, out var entry))
            {
                if (entry.Values.Values.TryGetValue(language, out var current) && current == text.Trim())
                {
                    unchanged++;
                    continue;
                }

                entry.SetLanguage(language, text, user.UserId, now);
                updated++;
            }
            else
            {
                var created = TranslationEntry.Create(c.Namespace, key, LocalizedText.Of((language, text)), user.UserId, now);
                if (created.IsFailure)
                {
                    return created.Error;
                }

                translations.Add(created.Value);
                added++;
            }
        }

        await bus.PublishAsync(new TranslationsChanged(c.Namespace, now), cancellationToken);
        await uow.SaveChangesAsync(cancellationToken);
        return new ImportResult(added, updated, unchanged);
    }
}

public sealed record GetStatsQuery : IQuery<IReadOnlyList<NamespaceStats>>;

internal sealed class GetStatsHandler(ITranslationRepository translations, LanguageSettings languages) : IQueryHandler<GetStatsQuery, IReadOnlyList<NamespaceStats>>
{
    public async Task<Result<IReadOnlyList<NamespaceStats>>> Handle(GetStatsQuery query, CancellationToken cancellationToken)
    {
        var rows = await translations.AllValuesAsync(cancellationToken);
        return rows.GroupBy(r => r.Namespace).OrderBy(g => g.Key, StringComparer.Ordinal).Select(g =>
        {
            var values = g.Select(r => LocalizedText.FromJson(r.Values)).ToList();
            return new NamespaceStats(g.Key, values.Count,
                languages.Supported.ToDictionary(l => l.Code, l => values.Count(v => v.Values.ContainsKey(l.Code))));
        }).ToList();
    }
}
