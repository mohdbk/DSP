using Dsp.Platform.Domain;
using Dsp.Platform.Domain.Text;

namespace Dsp.Catalog.Domain.Search;

/// <summary>
/// Catalogue search synonyms, managed in the back office: a term and the words that mean the same ("trademark" ↔
/// "trade mark", "licence" ↔ "license", Arabic variants). Matching works both ways: searching any of them finds the others.
/// Terms are stored normalised (lower case, Arabic letter variants folded), like the search index.
/// </summary>
public sealed class SearchSynonym : AggregateRoot<string>
{
    private SearchSynonym() { } // EF Core

    public List<string> Alternatives { get; private set; } = [];
    public DateTimeOffset UpdatedAt { get; private set; }
    public string UpdatedBy { get; private set; } = null!;

    public static Result<SearchSynonym> Create(string term, IEnumerable<string> alternatives, string actor, DateTimeOffset now)
    {
        var key = SearchNormalizer.Normalize(term);
        if (key.Length is 0 or > 60)
        {
            return Error.Validation("Synonyms.Invalid", "The term is required (at most 60 characters).", new Dictionary<string, string[]> { ["term"] = ["Required, at most 60 characters."] });
        }

        var synonym = new SearchSynonym { Id = key };
        var updated = synonym.Update(alternatives, actor, now);
        return updated.IsFailure ? updated.Error : synonym;
    }

    public Result Update(IEnumerable<string> alternatives, string actor, DateTimeOffset now)
    {
        var list = (alternatives ?? []).Select(SearchNormalizer.Normalize).Where(a => a.Length > 0 && a != Id).Distinct().ToList();
        if (list.Count is 0 or > 20 || list.Any(a => a.Length > 60))
        {
            return Error.Validation("Synonyms.Invalid", "Give 1 to 20 alternatives of at most 60 characters.", new Dictionary<string, string[]> { ["alternatives"] = ["1 to 20 alternatives, at most 60 characters each."] });
        }

        (Alternatives, UpdatedAt, UpdatedBy) = (list, now, actor);
        return Result.Success();
    }

    /// <summary>Every word meaning the same as <paramref name="word"/> under these synonyms, the word itself included.</summary>
    public static IReadOnlyList<string> Expand(string word, IEnumerable<SearchSynonym> synonyms)
    {
        var result = new HashSet<string>(StringComparer.Ordinal) { word };
        foreach (var s in synonyms.Where(s => s.Id == word || s.Alternatives.Contains(word)))
        {
            result.Add(s.Id);
            result.UnionWith(s.Alternatives);
        }

        return [.. result];
    }
}
