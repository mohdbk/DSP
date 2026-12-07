using Dsp.Content.Domain.Media;

namespace Dsp.Content.Domain.Tests;

public class MediaAssetEditTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 7, 8, 0, 0, TimeSpan.Zero);
    private static readonly string ShaA = new('a', 64);
    private static readonly string ShaB = new('b', 64);

    private static MediaAsset Video() => MediaAsset.Create(MediaKind.Video, "hero.mp4", "video/mp4", 1000, ShaA, "officer", Now);

    [Fact]
    public void Renaming_keeps_the_extension()
    {
        var media = Video();

        Assert.True(media.Rename("Dubai skyline.webm").IsSuccess);

        Assert.Equal("Dubai skyline.mp4", media.FileName);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("a/b")]
    public void Empty_or_path_names_are_refused(string name)
    {
        var media = Video();

        var result = media.Rename(name);

        Assert.True(result.IsFailure);
        Assert.Equal("hero.mp4", media.FileName);
    }

    [Fact]
    public void Replacing_keeps_the_id_and_moves_to_a_new_versioned_address()
    {
        var media = Video();
        var id = media.Id;
        var oldKey = media.StorageKey;
        var oldVersion = media.Version;

        var result = media.Replace(MediaKind.Video, "new.webm", "video/webm", 2000, ShaB, "admin", Now.AddDays(1));

        Assert.True(result.IsSuccess);
        Assert.Equal(oldKey, result.Value);
        Assert.Equal(id, media.Id);
        Assert.NotEqual(oldKey, media.StorageKey);
        Assert.NotEqual(oldVersion, media.Version);
        Assert.Equal("new.webm", media.FileName);
        Assert.Equal("video/webm", media.ContentType);
        Assert.Equal(2000, media.Size);
    }

    [Fact]
    public void A_video_cannot_be_replaced_by_an_image()
    {
        var media = Video();

        var result = media.Replace(MediaKind.Image, "poster.png", "image/png", 10, ShaB, "admin", Now);

        Assert.True(result.IsFailure);
        Assert.Equal("hero.mp4", media.FileName);
    }
}
