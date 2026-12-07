using Dsp.Platform.Domain;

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
}
