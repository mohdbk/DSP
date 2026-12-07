using Dsp.Platform.Domain.Localization;
using Dsp.Platform.Application.Lists;

namespace Dsp.Reference.Application.Lists;

/// <summary>Sortable / filterable fields of reference lists and their items.</summary>
public static class ReferenceLists
{
    public static readonly ListSpec<ListSummaryDto> Lists = new ListSpec<ListSummaryDto>()
        .Search((q, text) => q.Where(l => l.Code.Contains(text, StringComparison.OrdinalIgnoreCase) || l.Name.Values.Values.Any(v => v.Contains(text, StringComparison.OrdinalIgnoreCase))))
        .Sort("code", l => l.Code)
        .Sort("name", l => RequestLanguage.Pick(l.Name))
        .Sort("itemCount", l => l.ItemCount)
        .DefaultSort("code")
        .FilterIn("parentListCode", l => l.ParentListCode)
        .FilterBool("hasParent", l => l.ParentListCode != null);

    /// <summary>Items keep the list's own order unless a sort is asked for.</summary>
    public static readonly ListSpec<PublicItemDto> PublicItems = new ListSpec<PublicItemDto>()
        .Search((q, text) => q.Where(i => i.Code.Contains(text, StringComparison.OrdinalIgnoreCase) || i.Labels.Values.Values.Any(v => v.Contains(text, StringComparison.OrdinalIgnoreCase))))
        .Sort("code", i => i.Code)
        .Sort("label", i => RequestLanguage.Pick(i.Labels))
        .FilterIn("parent", i => i.ParentCode)
        .FilterIn("code", i => i.Code);

    public static readonly ListSpec<ItemDto> Items = new ListSpec<ItemDto>()
        .Search((q, text) => q.Where(i => i.Code.Contains(text, StringComparison.OrdinalIgnoreCase) || i.Labels.Values.Values.Any(v => v.Contains(text, StringComparison.OrdinalIgnoreCase))))
        .Sort("order", i => i.Order)
        .Sort("code", i => i.Code)
        .Sort("label", i => RequestLanguage.Pick(i.Labels))
        .DefaultSort("order", "code")
        .FilterIn("parent", i => i.ParentCode)
        .FilterBool("isActive", i => i.IsActive)
        .Facet("isActive", i => i.IsActive);
}
