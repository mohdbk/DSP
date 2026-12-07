using Dsp.Content.Domain.Media;
using Dsp.Content.Domain.Slides;
using Dsp.Platform.Domain.Localization;

namespace Dsp.Content.Application.Slides;

public sealed record MediaSourceDto(string Url, string Type);

public sealed record CtaDto(LocalizedText Label, string Href);

/// <summary>Public carousel slide.</summary>
public sealed record HeroSlideDto(
    Guid Id, string Kind, IReadOnlyList<MediaSourceDto> Sources, string? PosterUrl, string? ImageUrl,
    LocalizedText Title, LocalizedText? Subtitle, LocalizedText Alt, CtaDto? Cta, int DurationSeconds);

/// <summary>Back-office slide with editing state.</summary>
public sealed record AdminHeroSlideDto(
    Guid Id, int SortOrder, bool IsActive, bool IsVisibleNow, DateTimeOffset? StartsAt, DateTimeOffset? EndsAt, string Kind,
    IReadOnlyList<Guid> VideoMediaIds, Guid? PosterMediaId, Guid? ImageMediaId, IReadOnlyList<MediaSourceDto> Sources,
    string? PosterUrl, string? ImageUrl, LocalizedText Title, LocalizedText? Subtitle, LocalizedText Alt, CtaDto? Cta,
    int DurationSeconds, DateTimeOffset UpdatedAt, string UpdatedBy);

public sealed record HeroSlideInput(
    string Kind,
    IReadOnlyList<Guid>? VideoMediaIds,
    Guid? PosterMediaId,
    Guid? ImageMediaId,
    LocalizedText? Title,
    LocalizedText? Subtitle,
    LocalizedText? Alt,
    CtaDto? Cta,
    int? DurationSeconds,
    DateTimeOffset? StartsAt,
    DateTimeOffset? EndsAt,
    bool IsActive);

public sealed record MediaDto(Guid Id, string Kind, string FileName, string ContentType, long Size, string Url, DateTimeOffset UploadedAt);

internal static class ContentMapping
{
    /// <summary>The public address of a file, versioned by its content so it can be cached for good and still change when replaced.</summary>
    public static string Url(MediaAsset m) => $"/api/content/media/{m.Id}?v={m.Version}";

    private static string Url(Guid id, IReadOnlyDictionary<Guid, MediaAsset> media) =>
        media.TryGetValue(id, out var m) ? Url(m) : $"/api/content/media/{id}";

    public static MediaDto ToDto(this MediaAsset m) =>
        new(m.Id, m.Kind.ToString().ToLowerInvariant(), m.FileName, m.ContentType, m.Size, Url(m), m.UploadedAt);

    private static IReadOnlyList<MediaSourceDto> Sources(HeroSlide s, IReadOnlyDictionary<Guid, MediaAsset> media) =>
        [.. s.VideoMediaIds.Where(media.ContainsKey).Select(id => new MediaSourceDto(Url(media[id]), media[id].ContentType))];

    private static CtaDto? Cta(HeroSlide s) => s.Cta is { } c ? new CtaDto(c.Label, c.Href) : null;

    public static HeroSlideDto ToPublic(this HeroSlide s, IReadOnlyDictionary<Guid, MediaAsset> media) =>
        new(s.Id, s.Kind.ToString().ToLowerInvariant(), Sources(s, media),
            s.PosterMediaId is { } p ? Url(p, media) : null, s.ImageMediaId is { } i ? Url(i, media) : null,
            s.Title, s.Subtitle.IsEmpty ? null : s.Subtitle, s.AltText, Cta(s), s.DurationSeconds);

    public static AdminHeroSlideDto ToAdmin(this HeroSlide s, IReadOnlyDictionary<Guid, MediaAsset> media, DateTimeOffset now) =>
        new(s.Id, s.SortOrder, s.IsActive, s.IsVisibleAt(now), s.StartsAt, s.EndsAt, s.Kind.ToString().ToLowerInvariant(),
            s.VideoMediaIds, s.PosterMediaId, s.ImageMediaId, Sources(s, media),
            s.PosterMediaId is { } p ? Url(p, media) : null, s.ImageMediaId is { } i ? Url(i, media) : null,
            s.Title, s.Subtitle.IsEmpty ? null : s.Subtitle, s.AltText, Cta(s), s.DurationSeconds, s.UpdatedAt, s.UpdatedBy);
}
