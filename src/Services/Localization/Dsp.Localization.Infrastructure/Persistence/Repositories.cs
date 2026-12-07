using Dsp.Localization.Application;
using Dsp.Localization.Domain.Translations;
using Microsoft.EntityFrameworkCore;
using Language = Dsp.Localization.Domain.Languages.Language;

namespace Dsp.Localization.Infrastructure.Persistence;

internal sealed class LanguageRepository(LocalizationDbContext db) : ILanguageRepository
{
    public async Task<IReadOnlyList<Language>> ListAsync(CancellationToken cancellationToken) => await db.Languages.ToListAsync(cancellationToken);

    public async Task<Language?> GetAsync(string code, CancellationToken cancellationToken) =>
        await db.Languages.FirstOrDefaultAsync(l => l.Id == code, cancellationToken);

    public void Add(Language language) => db.Languages.Add(language);

    public void Remove(Language language) => db.Languages.Remove(language);
}

internal sealed class CurrencyRepository(LocalizationDbContext db) : ICurrencyRepository
{
    public async Task<IReadOnlyList<Dsp.Localization.Domain.Currencies.Currency>> ListAsync(CancellationToken cancellationToken) => await db.Currencies.ToListAsync(cancellationToken);

    public void Add(Dsp.Localization.Domain.Currencies.Currency currency) => db.Currencies.Add(currency);

    public void Remove(Dsp.Localization.Domain.Currencies.Currency currency) => db.Currencies.Remove(currency);
}

internal sealed class TranslationRepository(LocalizationDbContext db) : ITranslationRepository
{
    public Task<TranslationEntry?> GetAsync(string @namespace, string key, CancellationToken cancellationToken) =>
        db.Translations.FirstOrDefaultAsync(t => t.Namespace == @namespace && t.Key == key, cancellationToken);

    public async Task<IReadOnlyList<TranslationEntry>> ListNamespaceAsync(string @namespace, CancellationToken cancellationToken) =>
        await db.Translations.Where(t => t.Namespace == @namespace).ToListAsync(cancellationToken);

    /// <summary>Filters in memory: namespaces hold hundreds to a few thousand keys, and Values is a JSON document.</summary>
    public async Task<(IReadOnlyList<TranslationEntry> Items, int Total)> SearchAsync(
        string? @namespace, string? q, string? missingLanguage, int page, int pageSize, CancellationToken cancellationToken)
    {
        var query = db.Translations.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(@namespace))
        {
            query = query.Where(t => t.Namespace == @namespace);
        }

        IEnumerable<TranslationEntry> rows = await query.ToListAsync(cancellationToken);
        if (!string.IsNullOrWhiteSpace(q))
        {
            rows = rows.Where(t => t.Key.Contains(q, StringComparison.OrdinalIgnoreCase)
                                   || t.Values.Values.Values.Any(v => v.Contains(q, StringComparison.OrdinalIgnoreCase)));
        }

        if (!string.IsNullOrWhiteSpace(missingLanguage))
        {
            rows = rows.Where(t => !t.Values.Values.ContainsKey(missingLanguage));
        }

        var ordered = rows.OrderBy(t => t.Namespace, StringComparer.Ordinal).ThenBy(t => t.Key, StringComparer.Ordinal).ToList();
        return ([.. ordered.Skip((page - 1) * pageSize).Take(pageSize)], ordered.Count);
    }

    public async Task<IReadOnlyList<(string Namespace, string Values)>> AllValuesAsync(CancellationToken cancellationToken) =>
        [.. (await db.Translations.AsNoTracking().ToListAsync(cancellationToken)).Select(t => (t.Namespace, t.Values.ToJson()))];

    public void Add(TranslationEntry entry) => db.Translations.Add(entry);

    public void Remove(TranslationEntry entry) => db.Translations.Remove(entry);
}
