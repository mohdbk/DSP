using System.Text.RegularExpressions;
using Dsp.Platform.Domain;
using Dsp.Platform.Domain.Localization;

namespace Dsp.Catalog.Domain.Topics;

/// <summary>A catalogue category (e.g. Certificates, Students) used for navigation and filtering.</summary>
public sealed partial class Topic : AggregateRoot<string>
{
    private Topic() { } // EF Core

    public string Slug => Id;
    public LocalizedText Name { get; private set; } = null!;
    public string? Icon { get; private set; }
    public int Order { get; private set; }

    public static Result<Topic> Create(string slug, LocalizedText name, string? icon, int order, IReadOnlyList<string> requiredLanguages)
    {
        slug = slug.Trim().ToLowerInvariant();
        if (!SlugPattern().IsMatch(slug))
        {
            return Error.Validation("Catalog.InvalidTopic", "Topic slug must be kebab-case.", new Dictionary<string, string[]> { ["slug"] = ["Use lower-case kebab-case."] });
        }

        var topic = new Topic { Id = slug };
        var updated = topic.Update(name, icon, order, requiredLanguages);
        return updated.IsSuccess ? topic : updated.Error;
    }

    public Result Update(LocalizedText name, string? icon, int order, IReadOnlyList<string> requiredLanguages)
    {
        var missing = name.MissingLanguages(requiredLanguages);
        if (missing.Count > 0)
        {
            return Error.Validation("Catalog.InvalidTopic", "The topic name is required in every enabled language.",
                missing.ToDictionary(l => $"name/{l}", l => new[] { $"Translation required ({l})." }));
        }

        (Name, Icon, Order) = (name, icon, order);
        return Result.Success();
    }

    [GeneratedRegex("^[a-z0-9]+(-[a-z0-9]+)*$")]
    private static partial Regex SlugPattern();
}
