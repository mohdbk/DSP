using Dsp.Localization.Domain.Languages;
using Dsp.Localization.Domain.Translations;

namespace Dsp.Localization.Application;

public interface ILanguageRepository
{
    Task<IReadOnlyList<Language>> ListAsync(CancellationToken cancellationToken);
    Task<Language?> GetAsync(string code, CancellationToken cancellationToken);
    void Add(Language language);
    void Remove(Language language);
}

public interface ITranslationRepository
{
    Task<TranslationEntry?> GetAsync(string @namespace, string key, CancellationToken cancellationToken);
    Task<IReadOnlyList<TranslationEntry>> ListNamespaceAsync(string @namespace, CancellationToken cancellationToken);
    Task<(IReadOnlyList<TranslationEntry> Items, int Total)> SearchAsync(string? @namespace, string? q, string? missingLanguage, int page, int pageSize, CancellationToken cancellationToken);
    Task<IReadOnlyList<(string Namespace, string Values)>> AllValuesAsync(CancellationToken cancellationToken);
    void Add(TranslationEntry entry);
    void Remove(TranslationEntry entry);
}
