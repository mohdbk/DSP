using Dsp.Content.Domain.Media;
using Dsp.Platform.Domain;
using Dsp.Platform.Domain.Localization;

namespace Dsp.Content.Domain.Slides;

public sealed record CallToAction(LocalizedText Label, string Href);

/// <summary>Everything an editor can set on a slide; validated by <see cref="HeroSlide"/>.</summary>
public sealed record HeroSlideData(
    MediaKind Kind,
    IReadOnlyList<Guid> VideoMediaIds,
    Guid? PosterMediaId,
    Guid? ImageMediaId,
    LocalizedText Title,
    LocalizedText Subtitle,
    LocalizedText AltText,
    CallToAction? Cta,
    int? DurationSeconds,
    DateTimeOffset? StartsAt,
    DateTimeOffset? EndsAt,
    bool IsActive);

/// <summary>One slide of the portal home hero carousel (video with poster, or image).</summary>
public sealed class HeroSlide : AggregateRoot<Guid>
{
    public const int DefaultDurationSeconds = 7;
    public const int MinDurationSeconds = 3;
    public const int MaxDurationSeconds = 30;

    private List<Guid> _videoMediaIds = [];

    private HeroSlide() { } // EF Core

    public int SortOrder { get; private set; }
    public bool IsActive { get; private set; }
    public DateTimeOffset? StartsAt { get; private set; }
    public DateTimeOffset? EndsAt { get; private set; }
    public MediaKind Kind { get; private set; }
    public IReadOnlyList<Guid> VideoMediaIds => _videoMediaIds;
    public Guid? PosterMediaId { get; private set; }
    public Guid? ImageMediaId { get; private set; }
    public LocalizedText Title { get; private set; } = LocalizedText.Empty;
    public LocalizedText Subtitle { get; private set; } = LocalizedText.Empty;
    public LocalizedText AltText { get; private set; } = LocalizedText.Empty;
    public CallToAction? Cta { get; private set; }
    public int DurationSeconds { get; private set; } = DefaultDurationSeconds;
    public DateTimeOffset UpdatedAt { get; private set; }
    public string UpdatedBy { get; private set; } = null!;

    public IEnumerable<Guid> ReferencedMediaIds =>
        _videoMediaIds.Concat(new[] { PosterMediaId, ImageMediaId }.OfType<Guid>());

    public static Result<HeroSlide> Create(HeroSlideData data, int sortOrder, IReadOnlyList<string> requiredLanguages, string actor, DateTimeOffset now)
    {
        var slide = new HeroSlide { Id = Guid.CreateVersion7(), SortOrder = sortOrder };
        var result = slide.Update(data, requiredLanguages, actor, now);
        return result.IsSuccess ? slide : result.Error;
    }

    public Result Update(HeroSlideData data, IReadOnlyList<string> requiredLanguages, string actor, DateTimeOffset now)
    {
        var errors = Validate(data, requiredLanguages);
        if (errors.Count > 0)
        {
            return Error.Validation("Content.InvalidSlide", "The slide is invalid.", errors);
        }

        Kind = data.Kind;
        _videoMediaIds = data.Kind == MediaKind.Video ? [.. data.VideoMediaIds] : [];
        PosterMediaId = data.Kind == MediaKind.Video ? data.PosterMediaId : null;
        ImageMediaId = data.Kind == MediaKind.Image ? data.ImageMediaId : null;
        Title = data.Title;
        Subtitle = data.Subtitle;
        AltText = data.AltText;
        Cta = data.Cta;
        DurationSeconds = data.DurationSeconds ?? DefaultDurationSeconds;
        StartsAt = data.StartsAt;
        EndsAt = data.EndsAt;
        IsActive = data.IsActive;
        Touch(actor, now);
        return Result.Success();
    }

    public void SetActive(bool active, string actor, DateTimeOffset now)
    {
        IsActive = active;
        Touch(actor, now);
    }

    public void MoveTo(int sortOrder, string actor, DateTimeOffset now)
    {
        if (SortOrder != sortOrder)
        {
            SortOrder = sortOrder;
            Touch(actor, now);
        }
    }

    public bool IsVisibleAt(DateTimeOffset now) =>
        IsActive && (StartsAt is null || StartsAt <= now) && (EndsAt is null || EndsAt > now);

    private void Touch(string actor, DateTimeOffset now) => (UpdatedAt, UpdatedBy) = (now, actor);

    private static Dictionary<string, string[]> Validate(HeroSlideData d, IReadOnlyList<string> required)
    {
        var errors = new Dictionary<string, string[]>();

        void Complete(string field, LocalizedText text, bool mandatory)
        {
            if (text.IsEmpty)
            {
                if (mandatory)
                {
                    errors[field] = ["Required."];
                }

                return;
            }

            foreach (var missing in text.MissingLanguages(required))
            {
                errors[$"{field}/{missing}"] = [$"Translation required ({missing})."];
            }
        }

        Complete("title", d.Title, mandatory: true);
        Complete("subtitle", d.Subtitle, mandatory: false);
        Complete("alt", d.AltText, mandatory: true);

        if (d.Kind == MediaKind.Video)
        {
            if (d.VideoMediaIds.Count == 0) errors["videoMediaIds"] = ["At least one video source is required."];
            if (d.PosterMediaId is null) errors["posterMediaId"] = ["Videos need a poster image (shown before playback and with reduced motion)."];
        }
        else if (d.ImageMediaId is null)
        {
            errors["imageMediaId"] = ["An image is required."];
        }

        if (d.DurationSeconds is { } seconds && (seconds < MinDurationSeconds || seconds > MaxDurationSeconds))
        {
            errors["durationSeconds"] = [$"Duration must be between {MinDurationSeconds} and {MaxDurationSeconds} seconds."];
        }

        if (d.StartsAt is { } start && d.EndsAt is { } end && end <= start)
        {
            errors["endsAt"] = ["The end must be after the start."];
        }

        if (d.Cta is { } cta)
        {
            Complete("cta/label", cta.Label, mandatory: true);
            if (!IsValidHref(cta.Href))
            {
                errors["cta/href"] = ["Use a site path starting with \"/\" or an absolute https:// URL."];
            }
        }

        return errors;
    }

    public static bool IsValidHref(string? href) =>
        !string.IsNullOrWhiteSpace(href)
        && ((href.StartsWith('/') && !href.StartsWith("//", StringComparison.Ordinal))
            || (Uri.TryCreate(href, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps));
}
