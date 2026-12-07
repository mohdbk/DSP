using Dsp.Content.Application.Abstractions;
using Dsp.Content.Domain.Media;
using Dsp.Content.Domain.Slides;
using Dsp.Platform.Domain.Localization;

namespace Dsp.Content.Domain.Tests;

public sealed class HeroSlideTests
{
    private static readonly string[] Required = ["ar", "en"];
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);
    private static LocalizedText L(string en, string ar) => LocalizedText.Of(("en", en), ("ar", ar));

    private static HeroSlideData Video(Action<HeroSlideDataBuilder>? change = null)
    {
        var b = new HeroSlideDataBuilder();
        change?.Invoke(b);
        return b.Build();
    }

    [Fact]
    public void Valid_video_slide_is_created()
    {
        var slide = HeroSlide.Create(Video(), 0, Required, "editor", Now);
        Assert.True(slide.IsSuccess);
        Assert.True(slide.Value.IsVisibleAt(Now));
    }

    [Fact]
    public void Title_and_alt_are_required_in_every_required_language()
    {
        var result = HeroSlide.Create(Video(b => { b.Title = LocalizedText.Of(("en", "Only English")); b.Alt = LocalizedText.Empty; }), 0, Required, "e", Now);
        Assert.True(result.IsFailure);
        Assert.Contains("title/ar", result.Error.Details!.Keys);
        Assert.Contains("alt", result.Error.Details!.Keys);
    }

    [Fact]
    public void A_third_required_language_is_enforced()
    {
        var result = HeroSlide.Create(Video(), 0, ["ar", "en", "fr"], "e", Now);
        Assert.Contains("title/fr", result.Error.Details!.Keys);
    }

    [Fact]
    public void Video_needs_a_poster_and_a_source()
    {
        var result = HeroSlide.Create(Video(b => { b.Poster = null; b.Videos = []; }), 0, Required, "e", Now);
        Assert.Contains("posterMediaId", result.Error.Details!.Keys);
        Assert.Contains("videoMediaIds", result.Error.Details!.Keys);
    }

    [Fact]
    public void Schedule_end_must_follow_start_and_controls_visibility()
    {
        Assert.Contains("endsAt", HeroSlide.Create(Video(b => { b.Starts = Now; b.Ends = Now.AddDays(-1); }), 0, Required, "e", Now).Error.Details!.Keys);

        var later = HeroSlide.Create(Video(b => b.Starts = Now.AddDays(1)), 0, Required, "e", Now).Value;
        Assert.False(later.IsVisibleAt(Now));
        Assert.True(later.IsVisibleAt(Now.AddDays(2)));
    }

    [Theory]
    [InlineData("/services", true)]
    [InlineData("https://www.moet.gov.ae", true)]
    [InlineData("http://example.com", false)]
    [InlineData("//evil.example", false)]
    [InlineData("javascript:alert(1)", false)]
    public void Cta_href_must_be_a_site_path_or_https(string href, bool valid) =>
        Assert.Equal(valid, HeroSlide.IsValidHref(href));

    [Theory]
    [InlineData(2, false)]
    [InlineData(3, true)]
    [InlineData(30, true)]
    [InlineData(31, false)]
    public void Image_duration_is_bounded(int seconds, bool valid)
    {
        var data = new HeroSlideData(MediaKind.Image, [], null, Guid.NewGuid(), L("t", "ع"), LocalizedText.Empty, L("a", "ب"), null, seconds, null, null, true);
        Assert.Equal(valid, HeroSlide.Create(data, 0, Required, "e", Now).IsSuccess);
    }

    private sealed class HeroSlideDataBuilder
    {
        public IReadOnlyList<Guid> Videos { get; set; } = [Guid.NewGuid()];
        public Guid? Poster { get; set; } = Guid.NewGuid();
        public LocalizedText Title { get; set; } = L("Title", "عنوان");
        public LocalizedText Alt { get; set; } = L("Alt", "وصف");
        public DateTimeOffset? Starts { get; set; }
        public DateTimeOffset? Ends { get; set; }

        public HeroSlideData Build() =>
            new(MediaKind.Video, Videos, Poster, null, Title, LocalizedText.Empty, Alt,
                new CallToAction(L("Go", "اذهب"), "/services"), null, Starts, Ends, true);
    }
}

public sealed class MediaRulesTests
{
    [Theory]
    [InlineData("a.mp4", "video/mp4", 1_000, true)]
    [InlineData("a.webm", "video/webm", 1_000, true)]
    [InlineData("a.webp", "image/webp", 1_000, true)]
    [InlineData("a.mp4", "video/webm", 1_000, false)]   // extension mismatch
    [InlineData("a.gif", "image/gif", 1_000, false)]     // type not allowed
    [InlineData("a.png", "image/png", 11L * 1024 * 1024, false)] // image > 10 MB
    [InlineData("a.mp4", "video/mp4", 201L * 1024 * 1024, false)] // video > 200 MB
    public void Validates_type_extension_and_size(string name, string type, long size, bool valid) =>
        Assert.Equal(valid, MediaAsset.Validate(name, type, size).IsSuccess);
}

public sealed class ByteRangeTests
{
    [Theory]
    [InlineData("bytes=0-499", 1000, 0, 499)]
    [InlineData("bytes=500-", 1000, 500, 999)]
    [InlineData("bytes=-200", 1000, 800, 999)]
    [InlineData("bytes=900-5000", 1000, 900, 999)]
    public void Parses_single_ranges(string header, long size, long from, long to)
    {
        var range = ByteRange.Parse(header, size, out var unsatisfiable);
        Assert.False(unsatisfiable);
        Assert.Equal(new ByteRange(from, to), range);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("items=0-1")]
    [InlineData("bytes=0-1,5-9")]
    public void Ignores_absent_or_unsupported_headers(string? header)
    {
        Assert.Null(ByteRange.Parse(header, 1000, out var unsatisfiable));
        Assert.False(unsatisfiable);
    }

    [Theory]
    [InlineData("bytes=1000-")]
    [InlineData("bytes=500-100")]
    [InlineData("bytes=-0")]
    public void Flags_unsatisfiable_ranges(string header)
    {
        Assert.Null(ByteRange.Parse(header, 1000, out var unsatisfiable));
        Assert.True(unsatisfiable);
    }
}
