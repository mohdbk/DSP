using Dsp.Platform.Domain.Localization;
using Dsp.Reference.Domain.Lists;

namespace Dsp.Reference.Domain.Tests;

public class ReferenceListTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 4, 8, 0, 0, TimeSpan.Zero);
    private static LocalizedText L(string en) => LocalizedText.Of(("en", en), ("ar", en));

    [Fact]
    public void Items_are_added_updated_and_deactivated_never_removed()
    {
        var list = ReferenceList.Create("legal-forms", L("Legal forms"), null, null, "admin", Now).Value;
        list.UpsertItem("llc", L("LLC"), 10, null, new Dictionary<string, string> { ["outsystems"] = "5C13C68A" }, "admin", Now);
        list.UpsertItem("llc", L("Limited liability company"), 5, null, null, "admin", Now); // same code: updates

        var item = Assert.Single(list.Items);
        Assert.Equal(("Limited liability company", 5), (item.Labels.Get("en"), item.Order));
        Assert.True(list.SetItemActive("llc", false, "admin", Now).IsSuccess);
        Assert.False(Assert.Single(list.Items).IsActive);
        Assert.Equal(4, list.Version); // created, two upserts, deactivated
    }

    [Fact]
    public void External_codes_map_old_values_for_migration()
    {
        var list = ReferenceList.Create("legal-forms", L("Legal forms"), null, null, "admin", Now).Value;
        list.UpsertItem("llc", L("LLC"), 10, null, new Dictionary<string, string> { ["outsystems"] = "5c13c68a-0ad3" }, "admin", Now);
        Assert.Equal("llc", list.FindByExternalCode("outsystems", "5C13C68A-0AD3")?.Code);
        Assert.Null(list.FindByExternalCode("outsystems", "unknown"));
    }

    [Fact]
    public void Codes_parents_and_labels_are_validated()
    {
        Assert.True(ReferenceList.Create("Legal Forms", L("x"), null, null, "a", Now).IsFailure);
        var areas = ReferenceList.Create("areas", L("Areas"), null, "emirates", "a", Now).Value;
        Assert.True(areas.UpsertItem("deira", L("Deira"), 1, null, null, "a", Now).IsFailure);      // needs a parent item
        Assert.True(areas.UpsertItem("deira", L("Deira"), 1, "dubai", null, "a", Now).IsSuccess);
        Assert.True(areas.UpsertItem("Bad Code", L("x"), 1, "dubai", null, "a", Now).IsFailure);
        Assert.True(areas.UpsertItem("x", LocalizedText.Empty, 1, "dubai", null, "a", Now).IsFailure);
        Assert.True(areas.Update(L("Areas"), null, null, "a", Now).IsFailure);                      // parent cannot change once items exist
    }
}
