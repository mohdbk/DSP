using System.Text.RegularExpressions;
using Dsp.Platform.Domain;
using Dsp.Platform.Domain.Localization;

namespace Dsp.Reference.Domain.Lists;

/// <summary>
/// A list of values reused across forms, entity types and services — legal forms, sectors, emirates, activity codes,
/// rejection reasons… — managed in the back office. Items are never deleted, only deactivated, so stored codes stay
/// valid. Items may belong to an item of a parent list (e.g. areas under emirates) and carry codes from external systems
/// (e.g. the value the old OutSystems system used), which gives data migrations their old-to-new mapping.
/// </summary>
public sealed partial class ReferenceList : AggregateRoot<string>
{
    public const int MaxItems = 2000;
    private readonly List<ReferenceItem> _items = [];

    private ReferenceList() { } // EF Core

    public LocalizedText Name { get; private set; } = null!;
    public LocalizedText? Description { get; private set; }

    /// <summary>When set, every item names a parent item of this list (hierarchies such as emirate → area).</summary>
    public string? ParentListCode { get; private set; }

    /// <summary>Incremented on every change (clients and other modules cache by version).</summary>
    public int Version { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }
    public string UpdatedBy { get; private set; } = null!;
    public IReadOnlyList<ReferenceItem> Items => _items;

    [GeneratedRegex("^[a-z][a-z0-9]*(-[a-z0-9]+)*$")]
    private static partial Regex CodePattern();

    [GeneratedRegex("^[a-z0-9]+([-_.][a-z0-9]+)*$")]
    private static partial Regex ItemCodePattern();

    public static Result<ReferenceList> Create(string code, LocalizedText name, LocalizedText? description, string? parentListCode, string actor, DateTimeOffset now, IReadOnlyCollection<string>? requiredLanguages = null)
    {
        var errors = new FieldErrors();
        if (string.IsNullOrWhiteSpace(code) || code.Length > 64 || !CodePattern().IsMatch(code))
        {
            errors.Add("code", "referenceList.code", "Use lower-case letters, digits and dashes, such as \"legal-forms\".");
        }

        var list = new ReferenceList { Id = code ?? string.Empty };
        var updated = list.Apply(name, description, parentListCode, actor, now, errors, requiredLanguages);
        return updated.IsFailure ? updated.Error : list;
    }

    public Result Update(LocalizedText name, LocalizedText? description, string? parentListCode, string actor, DateTimeOffset now, IReadOnlyCollection<string>? requiredLanguages = null) =>
        Apply(name, description, parentListCode, actor, now, new FieldErrors(), requiredLanguages);

    private Result Apply(LocalizedText name, LocalizedText? description, string? parentListCode, string actor, DateTimeOffset now, FieldErrors errors, IReadOnlyCollection<string>? requiredLanguages)
    {
        errors.RequireText("name", name, requiredLanguages);

        var parent = string.IsNullOrWhiteSpace(parentListCode) ? null : parentListCode.Trim();
        if (parent == Id)
        {
            errors.Add("parentListCode", "referenceList.selfParent", "A list cannot be its own parent.");
        }
        else if (parent != ParentListCode && _items.Count > 0)
        {
            errors.Add("parentListCode", "referenceList.parentFixed", "The parent list cannot change once the list has items.");
        }

        if (errors.Any)
        {
            return errors.ToError("Reference.Invalid");
        }

        (Name, Description, ParentListCode) = (name, description is { IsEmpty: false } ? description : null, parent);
        Touch(actor, now);
        return Result.Success();
    }

    /// <summary>Adds an item or updates its labels, order, parent and external codes (the code itself never changes).</summary>
    public Result<ReferenceItem> UpsertItem(
        string code, LocalizedText labels, int order, string? parentCode, IReadOnlyDictionary<string, string>? externalCodes, string actor, DateTimeOffset now, IReadOnlyCollection<string>? requiredLanguages = null)
    {
        var itemCode = (code ?? string.Empty).Trim();
        var errors = new FieldErrors();
        if (itemCode.Length is 0 or > 64 || !ItemCodePattern().IsMatch(itemCode))
        {
            errors.Add("code", "referenceList.itemCode", "Use lower-case letters, digits, dashes, dots or underscores, such as \"llc\".");
        }

        errors.RequireText("labels", labels, requiredLanguages);

        var parent = string.IsNullOrWhiteSpace(parentCode) ? null : parentCode.Trim();
        if ((ParentListCode is null) != (parent is null))
        {
            errors.Add("parentCode", ParentListCode is null
                ? Message.Of("referenceList.noParent", "This list has no parent list.")
                : Message.Of("referenceList.chooseParent", "Choose the parent item from \"{{list}}\".", ("list", ParentListCode)));
        }

        var external = new Dictionary<string, string>(externalCodes ?? new Dictionary<string, string>());
        if (external.Any(e => string.IsNullOrWhiteSpace(e.Key) || e.Key.Length > 50 || string.IsNullOrWhiteSpace(e.Value) || e.Value.Length > 200))
        {
            errors.Add("externalCodes", "referenceList.externalCodes", "Each outside code needs a system name (at most 50 characters) and a value (at most 200).");
        }

        if (errors.Any)
        {
            return errors.ToError("Reference.Invalid");
        }

        if (_items.FirstOrDefault(i => i.Code == itemCode) is { } existing)
        {
            existing.Update(labels, order, parent, external);
            Touch(actor, now);
            return existing;
        }

        if (_items.Count >= MaxItems)
        {
            return Invalid("items", Message.Of("referenceList.maxItems", "A list holds at most {{max}} items.", ("max", MaxItems)));
        }

        var item = new ReferenceItem(itemCode, labels, order, parent, external);
        _items.Add(item);
        Touch(actor, now);
        return item;
    }

    public Result SetItemActive(string code, bool active, string actor, DateTimeOffset now)
    {
        if (_items.FirstOrDefault(i => i.Code == code) is not { } item)
        {
            return Error.NotFound("Reference.ItemNotFound", $"Item '{code}' is not in list '{Id}'.");
        }

        item.SetActive(active);
        Touch(actor, now);
        return Result.Success();
    }

    /// <summary>The item an external system's code maps to (for data migration), if any.</summary>
    public ReferenceItem? FindByExternalCode(string system, string value) =>
        _items.FirstOrDefault(i => i.ExternalCodes.TryGetValue(system, out var v) && string.Equals(v, value, StringComparison.OrdinalIgnoreCase));

    private void Touch(string actor, DateTimeOffset now) => (Version, UpdatedAt, UpdatedBy) = (Version + 1, now, actor);

    private static Error Invalid(string field, Message message) => Error.Invalid("Reference.Invalid", field, message);
}

/// <summary>One value of a list: a stable code with labels per language.</summary>
public sealed class ReferenceItem
{
    private ReferenceItem() { } // EF Core

    internal ReferenceItem(string code, LocalizedText labels, int order, string? parentCode, Dictionary<string, string> externalCodes)
    {
        (Code, Labels, Order, ParentCode, ExternalCodes, IsActive) = (code, labels, order, parentCode, externalCodes, true);
    }

    public string Code { get; private set; } = null!;
    public LocalizedText Labels { get; private set; } = null!;
    public int Order { get; private set; }
    public string? ParentCode { get; private set; }
    public bool IsActive { get; private set; }

    /// <summary>Codes of this value in other systems, by system name (e.g. { "outsystems": "5c13c68a-…" }).</summary>
    public Dictionary<string, string> ExternalCodes { get; private set; } = [];

    internal void Update(LocalizedText labels, int order, string? parentCode, Dictionary<string, string> externalCodes) =>
        (Labels, Order, ParentCode, ExternalCodes) = (labels, order, parentCode, externalCodes);

    internal void SetActive(bool active) => IsActive = active;
}
