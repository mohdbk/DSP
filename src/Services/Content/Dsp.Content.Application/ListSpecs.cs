using Dsp.Content.Application.Media;
using Dsp.Content.Application.Slides;
using Dsp.Platform.Application.Lists;

namespace Dsp.Content.Application;

/// <summary>Sortable / filterable fields of content lists.</summary>
public static class ContentLists
{
    /// <summary>Public slides keep their configured order.</summary>
    public static readonly ListSpec<HeroSlideDto> PublicSlides = new ListSpec<HeroSlideDto>()
        .FilterIn("kind", s => s.Kind);

    public static readonly ListSpec<AdminHeroSlideDto> Slides = new ListSpec<AdminHeroSlideDto>()
        .Search((q, text) => q.Where(s => s.Title.Values.Values.Any(v => v.Contains(text, StringComparison.OrdinalIgnoreCase))))
        .Sort("sortOrder", s => s.SortOrder)
        .Sort("updatedAt", s => s.UpdatedAt)
        .DefaultSort("sortOrder")
        .FilterBool("isActive", s => s.IsActive)
        .FilterBool("isVisibleNow", s => s.IsVisibleNow)
        .FilterIn("kind", s => s.Kind)
        .Facet("kind", s => s.Kind);

    public static readonly ListSpec<MediaDto> Media = new ListSpec<MediaDto>()
        .Search((q, text) => q.Where(m => m.FileName.Contains(text, StringComparison.OrdinalIgnoreCase)))
        .Sort("uploadedAt", m => m.UploadedAt)
        .Sort("fileName", m => m.FileName)
        .Sort("size", m => m.Size)
        .DefaultSort("-uploadedAt")
        .FilterIn("kind", m => m.Kind)
        .Facet("kind", m => m.Kind);
}
