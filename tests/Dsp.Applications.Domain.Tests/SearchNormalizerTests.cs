using Dsp.Platform.Domain.Text;

namespace Dsp.Applications.Domain.Tests;

public sealed class SearchNormalizerTests
{
    [Theory]
    [InlineData("أحمد", "احمد")]
    [InlineData("إبراهيم", "ابراهيم")]
    [InlineData("مَدْرَسَة", "مدرسه")]
    [InlineData("مستشفى", "مستشفي")]
    [InlineData("١٢٣٤", "1234")]
    [InlineData("  Café   Équivalence ", "cafe equivalence")]
    public void Normalizes_arabic_and_latin_for_search(string input, string expected) =>
        Assert.Equal(expected, SearchNormalizer.Normalize(input));
}
