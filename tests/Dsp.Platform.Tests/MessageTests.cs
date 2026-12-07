using Dsp.Platform.Domain;
using Dsp.Platform.Domain.Localization;

namespace Dsp.Platform.Tests;

public class MessageTests
{
    [Fact]
    public void Fills_placeholders_in_the_text_or_a_translation()
    {
        var m = Message.Of("x.y", "{{code}} is not enabled.", ("code", "USD"));

        Assert.Equal("USD is not enabled.", m.Format());
        Assert.Equal("USD غير مفعّلة.", m.Format("{{ code }} غير مفعّلة."));
        Assert.Equal("{{other}} stays", m.Format("{{other}} stays"));
    }

    [Fact]
    public void Field_errors_collect_and_merge_older_validation_errors()
    {
        var errors = new FieldErrors()
            .Add("name", "a.name", "Name is required.")
            .Merge(Error.Validation("Old", "Old message", new Dictionary<string, string[]> { ["email"] = ["Email is not valid."] }))
            .Merge(Error.Validation("Old", "No fields"), field: "phone");

        var error = errors.ToError("Test.Invalid");

        Assert.Equal(ErrorType.Validation, error.Type);
        Assert.Equal(["email", "name", "phone"], error.Details!.Keys.Order());
        Assert.Equal("No fields", error.Details["phone"][0]);
        Assert.Equal(string.Empty, error.FieldMessages!["email"][0].Key); // shown as written
    }

    [Fact]
    public void Required_texts_follow_the_required_languages()
    {
        string[] required = ["ar", "en"];

        var partial = new FieldErrors();
        Assert.False(partial.RequireText("name", LocalizedText.Of(("en", "Licence")), required));
        Assert.Equal(["name/ar"], partial.Fields);
        Assert.Equal("validation.translationMissing", partial.ToError("X").FieldMessages!["name/ar"][0].Key);

        var empty = new FieldErrors();
        empty.RequireText("name", null, required);
        Assert.Equal(["name/ar", "name/en"], empty.Fields.Order());

        var noneRequired = new FieldErrors();
        Assert.False(noneRequired.RequireText("name", LocalizedText.Empty, []));
        Assert.Equal(["name"], noneRequired.Fields);
        Assert.True(new FieldErrors().RequireText("name", LocalizedText.Of(("en", "Licence")), []));
        Assert.True(new FieldErrors().RequireText("name", LocalizedText.Of(("en", "Licence"), ("ar", "رخصة")), required));
    }
}
