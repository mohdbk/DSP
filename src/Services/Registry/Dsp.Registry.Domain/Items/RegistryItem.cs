using System.Globalization;
using System.Text.RegularExpressions;
using Dsp.Platform.Domain;
using Dsp.Platform.Domain.Localization;

namespace Dsp.Registry.Domain.Items;

[Flags]
public enum HolderKinds
{
    Person = 1,

    /// <summary>An entity (organisation, establishment, association…); <see cref="RegistryItemType.HolderEntityTypes"/> can narrow which types.</summary>
    Entity = 2,
    Any = Person | Entity,
}

/// <summary>
/// A kind of registry item (commercial licence, equivalency certificate, trademark registration…), managed in the database
/// like services: name, numbering, default validity and who may hold it. One generic model instead of a table per domain.
/// </summary>
public sealed partial class RegistryItemType : AggregateRoot<string>
{
    private RegistryItemType() { } // EF Core

    public LocalizedText Name { get; private set; } = null!;
    public LocalizedText? Description { get; private set; }

    /// <summary>Number prefix, e.g. "LIC" → "LIC-2026-000123".</summary>
    public string NumberPrefix { get; private set; } = null!;

    /// <summary>Default validity of a new or renewed item; null = does not expire.</summary>
    public int? ValidityMonths { get; private set; }

    /// <summary>
    /// Longest term one issue or renewal may grant (e.g. 36 = "1 to 3 years"); null = the default validity is also the
    /// longest. Workflows may grant a shorter or longer term (e.g. chosen by the applicant) up to this limit.
    /// </summary>
    public int? MaxTermMonths { get; private set; }

    /// <summary>Days before expiry to remind the holder on, e.g. [60, 30, 7] (empty = no reminders).</summary>
    public List<int> ReminderDays { get; private set; } = [];

    /// <summary>Reminder texts per language; placeholders {type}, {number} and {expiresOn} are filled in.</summary>
    public LocalizedText? ReminderTitle { get; private set; }

    public LocalizedText? ReminderBody { get; private set; }

    public static readonly LocalizedText DefaultReminderTitle =
        LocalizedText.Of(("en", "{type} expires soon"), ("ar", "{type} على وشك الانتهاء"));

    public static readonly LocalizedText DefaultReminderBody =
        LocalizedText.Of(("en", "{number} expires on {expiresOn}. Renew it in time to avoid interruption."),
            ("ar", "تنتهي صلاحية {number} بتاريخ {expiresOn}. يرجى التجديد في الوقت المناسب لتجنب الانقطاع."));

    public Result SetReminders(IReadOnlyCollection<int>? days, LocalizedText? title, LocalizedText? body, string actor, DateTimeOffset now)
    {
        var list = (days ?? []).Distinct().OrderDescending().ToList();
        if (list.Count > 0 && ValidityMonths is null)
        {
            return Error.Invalid("Registry.InvalidType", "reminderDays", Message.Of("itemType.remindersNeedValidity", "Items of this type do not expire. Set a validity first to add reminders."));
        }

        if (list.Count > 10 || list.Any(d => d is < 1 or > 365))
        {
            return Error.Invalid("Registry.InvalidType", "reminderDays", Message.Of("itemType.reminders", "Use at most 10 reminders, each 1 to 365 days before expiry."));
        }

        // Stored, not implied: administrators see and edit the actual texts.
        (ReminderDays, ReminderTitle, ReminderBody, UpdatedAt, UpdatedBy) = (list,
            list.Count == 0 ? null : title is { IsEmpty: false } ? title : DefaultReminderTitle,
            list.Count == 0 ? null : body is { IsEmpty: false } ? body : DefaultReminderBody,
            now, actor);
        return Result.Success();
    }

    public HolderKinds Holders { get; private set; }

    /// <summary>Entity types whose entities may hold this item (empty = any entity type).</summary>
    public List<string> HolderEntityTypes { get; private set; } = [];

    public bool IsActive { get; private set; }

    /// <summary>
    /// When set, every item of this type belongs to a parent item of that type held by the same holder — e.g. a branch
    /// under its commercial licence, a product registration under its agency.
    /// </summary>
    public string? ParentTypeCode { get; private set; }

    /// <summary>Numbering state (restarts every year); updated under optimistic concurrency.</summary>
    public int SequenceYear { get; private set; }
    public int LastSequence { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }
    public string UpdatedBy { get; private set; } = null!;

    [GeneratedRegex("^[a-z][a-z0-9]*(-[a-z0-9]+)*$")]
    private static partial Regex CodePattern();

    [GeneratedRegex("^[A-Z][A-Z0-9]{1,9}$")]
    private static partial Regex PrefixPattern();

    public static Result<RegistryItemType> Create(string code, LocalizedText name, LocalizedText? description, string numberPrefix,
        int? validityMonths, HolderKinds holders, string actor, DateTimeOffset now, IReadOnlyCollection<string>? requiredLanguages = null)
    {
        var errors = new FieldErrors();
        if (string.IsNullOrWhiteSpace(code) || !CodePattern().IsMatch(code) || code.Length > 64)
        {
            errors.Add("code", "itemType.code", "Use lower-case letters, digits and dashes.");
        }

        var type = new RegistryItemType { Id = code ?? string.Empty, IsActive = true };
        var updated = type.Apply(name, description, numberPrefix, validityMonths, holders, actor, now, errors, requiredLanguages);
        return updated.IsFailure ? updated.Error : type;
    }

    public Result Update(LocalizedText name, LocalizedText? description, string numberPrefix, int? validityMonths, HolderKinds holders,
        string actor, DateTimeOffset now, IReadOnlyCollection<string>? requiredLanguages = null) => Apply(name, description, numberPrefix, validityMonths, holders, actor, now, new FieldErrors(), requiredLanguages);

    private Result Apply(LocalizedText name, LocalizedText? description, string numberPrefix, int? validityMonths, HolderKinds holders,
        string actor, DateTimeOffset now, FieldErrors errors, IReadOnlyCollection<string>? requiredLanguages)
    {
        errors.RequireText("name", name, requiredLanguages);
        if (string.IsNullOrWhiteSpace(numberPrefix) || !PrefixPattern().IsMatch(numberPrefix)) errors.Add("numberPrefix", "itemType.prefix", "Use 2 to 10 capital letters or digits, starting with a letter.");
        if (validityMonths is < 1 or > 1200) errors.Add("validityMonths", "itemType.validity", "Use 1 to 1200 months.");
        else if (MaxTermMonths is { } max && (validityMonths is null || validityMonths > max)) errors.Add("validityMonths", "itemType.validityOverMax", "The validity cannot be longer than the maximum term. Change the maximum first.");
        if (holders == 0 || (holders & ~HolderKinds.Any) != 0) errors.Add("holders", "itemType.holders", "Choose who can hold this item.");
        if (errors.Any)
        {
            return errors.ToError("Registry.InvalidType");
        }

        (Name, Description, NumberPrefix, ValidityMonths, Holders, UpdatedAt, UpdatedBy) =
            (name, description, numberPrefix, validityMonths, holders, now, actor);
        return Result.Success();
    }

    public void SetActive(bool active, string actor, DateTimeOffset now) => (IsActive, UpdatedAt, UpdatedBy) = (active, now, actor);

    /// <summary>Certificate layout (Documents module) issued with every issue, renewal and amendment; null = none.</summary>
    public string? CertificateTemplateCode { get; private set; }

    public Result SetCertificateTemplate(string? code, string actor, DateTimeOffset now)
    {
        var value = string.IsNullOrWhiteSpace(code) ? null : code.Trim();
        if (value is not null && (value.Length > 64 || !System.Text.RegularExpressions.Regex.IsMatch(value, "^[a-z][a-z0-9]*(-[a-z0-9]+)*$")))
        {
            return Error.Invalid("Registry.InvalidItemType", "certificateTemplateCode", Message.Of("itemType.certificate", "Use the layout's code, such as trade-licence-certificate."));
        }

        (CertificateTemplateCode, UpdatedAt, UpdatedBy) = (value, now, actor);
        return Result.Success();
    }

    public void SetHolderEntityTypes(IEnumerable<string>? codes, string actor, DateTimeOffset now) =>
        (HolderEntityTypes, UpdatedAt, UpdatedBy) = ([.. (codes ?? []).Where(c => !string.IsNullOrWhiteSpace(c)).Select(c => c.Trim()).Distinct()], now, actor);

    public Result SetMaxTerm(int? maxTermMonths, string actor, DateTimeOffset now)
    {
        if (maxTermMonths is { } max)
        {
            if (ValidityMonths is null)
            {
                return Error.Invalid("Registry.InvalidType", "maxTermMonths", Message.Of("itemType.termNeedsValidity", "Items of this type do not expire. Set a validity first, or leave the maximum term empty."));
            }

            if (max < ValidityMonths || max > 1200)
            {
                return Error.Invalid("Registry.InvalidType", "maxTermMonths", Message.Of("itemType.maxTerm", "Use {{min}} to 1200 months (at least the validity).", ("min", ValidityMonths)));
            }
        }

        (MaxTermMonths, UpdatedAt, UpdatedBy) = (maxTermMonths, now, actor);
        return Result.Success();
    }

    /// <summary>Checks a term granted by an issue or renewal against this type's rules.</summary>
    public Result CheckTerm(int months)
    {
        if (ValidityMonths is null)
        {
            return Error.Invalid("Registry.NoTerm", Message.Of("item.noTerm", "A {{type}} does not expire, so it has no term to grant or renew.", ("type", Id)));
        }

        var max = MaxTermMonths ?? ValidityMonths.Value;
        return months < 1 || months > max
            ? Error.Invalid("Registry.TermNotAllowed", "months", Message.Of("item.term", "Choose 1 to {{max}} months.", ("max", max)))
            : Result.Success();
    }

    public Result SetParentType(string? parentTypeCode, string actor, DateTimeOffset now)
    {
        var code = string.IsNullOrWhiteSpace(parentTypeCode) ? null : parentTypeCode.Trim();
        if (code == Id)
        {
            return Error.Invalid("Registry.InvalidType", "parentTypeCode", Message.Of("itemType.selfParent", "A type cannot be its own parent. Choose a different type."));
        }

        (ParentTypeCode, UpdatedAt, UpdatedBy) = (code, now, actor);
        return Result.Success();
    }

    /// <summary>The next number, e.g. "LIC-2026-000124" (the caller saves under concurrency control).</summary>
    public string AllocateNumber(DateTimeOffset now)
    {
        if (SequenceYear != now.Year)
        {
            (SequenceYear, LastSequence) = (now.Year, 0);
        }

        LastSequence++;
        return $"{NumberPrefix}-{now.Year}-{LastSequence.ToString("000000", CultureInfo.InvariantCulture)}";
    }
}

public enum RegistryItemStatus
{
    Active,
    Suspended,
    Expired,
    Revoked,
    Cancelled,
}

public enum HolderKind
{
    Person,
    Entity,
}

/// <summary>Who holds an item: a person (user id) or an entity (id + the profile version at issue/last change).</summary>
public sealed record ItemHolder(HolderKind Kind, string Id, LocalizedText Name, int? EntityVersion = null, string? EntityTypeCode = null);

/// <summary>
/// An issued registry item (licence, certificate, registration…): number, holder, status, validity, the data it certifies
/// (JSON) and its full history. Created and changed by service workflows (issue / renew / amend / revoke steps) and by staff.
/// </summary>
public sealed class RegistryItem : AggregateRoot<Guid>
{
    private readonly List<RegistryItemEvent> _history = [];

    private RegistryItem() { } // EF Core

    public string TypeCode { get; private set; } = null!;
    public string Number { get; private set; } = null!;

    /// <summary>
    /// Random code the holder shares so others can check the record on the public verify page (the number alone is
    /// sequential and could be used to list holders). Null only for records issued before codes existed, until the backfill.
    /// </summary>
    public string? VerificationCode { get; private set; }

    public ItemHolder Holder { get; private set; } = null!;
    public RegistryItemStatus Status { get; private set; }
    public DateTimeOffset IssuedAt { get; private set; }
    public DateTimeOffset? ExpiresAt { get; private set; }

    /// <summary>The data the item certifies, as a JSON object (e.g. activities, address, grade).</summary>
    public string Data { get; private set; } = "{}";

    public Guid? SourceApplicationId { get; private set; }

    /// <summary>Reminder thresholds (days before expiry) already sent for the current validity; cleared on renewal.</summary>
    public List<int> RemindersSent { get; private set; } = [];

    /// <summary>
    /// The reminder due now, if any: the most urgent threshold reached and not yet sent. Every threshold reached is marked
    /// sent, so a holder never gets a burst of stale reminders (e.g. after reminders were switched on late).
    /// </summary>
    public int? TakeDueReminder(IReadOnlyCollection<int> reminderDays, DateTimeOffset now)
    {
        if (Status != RegistryItemStatus.Active || ExpiresAt is not { } expires || expires <= now)
        {
            return null;
        }

        var daysLeft = (expires - now).TotalDays;
        var reached = reminderDays.Where(d => daysLeft <= d && !RemindersSent.Contains(d)).ToList();
        if (reached.Count == 0)
        {
            return null;
        }

        RemindersSent = [.. RemindersSent, .. reached];
        UpdatedAt = now;
        return reached.Min();
    }

    /// <summary>The item this one belongs to (see <see cref="RegistryItemType.ParentTypeCode"/>), e.g. a branch's licence.</summary>
    public Guid? ParentItemId { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public IReadOnlyList<RegistryItemEvent> History => _history;

    public static Result<RegistryItem> Issue(RegistryItemType type, ItemHolder holder, string data, Guid? applicationId, string actor, DateTimeOffset now,
        RegistryItem? parent = null, int? months = null)
    {
        if (months is { } term && type.CheckTerm(term) is { IsFailure: true } badTerm)
        {
            return badTerm.Error;
        }

        if (type.ParentTypeCode is { } parentType)
        {
            if (parent is null || parent.TypeCode != parentType)
            {
                return Error.Invalid("Registry.ParentRequired", "parentItemId", Message.Of("item.parentRequired", "Choose the {{parent}} this belongs to.", ("parent", parentType)));
            }
        }
        else if (parent is not null)
        {
            return Error.Invalid("Registry.ParentNotAllowed", Message.Of("item.parentNotAllowed", "A {{type}} does not belong to another item.", ("type", type.Id)));
        }

        if (parent is not null)
        {
            if (parent.Holder.Kind != holder.Kind || parent.Holder.Id != holder.Id)
            {
                return Error.Invalid("Registry.ParentHolder", Message.Of("item.parentHolder", "The parent item must have the same holder."));
            }

            if (parent.Status is not (RegistryItemStatus.Active or RegistryItemStatus.Suspended))
            {
                return RegistryItemErrors.Ended(parent.Status);
            }
        }

        if (!type.IsActive)
        {
            return Error.Conflict("Registry.TypeInactive", $"Registry item type '{type.Id}' is not active.");
        }

        var allowed = holder.Kind == HolderKind.Person ? HolderKinds.Person : HolderKinds.Entity;
        if ((type.Holders & allowed) == 0
            || (holder.Kind == HolderKind.Entity && type.HolderEntityTypes.Count > 0 && !type.HolderEntityTypes.Contains(holder.EntityTypeCode ?? string.Empty)))
        {
            return Error.Invalid("Registry.HolderNotAllowed", "holder", holder.Kind == HolderKind.Person
                ? Message.Of("item.personNotAllowed", "A person cannot hold a {{type}}.", ("type", type.Id))
                : Message.Of("item.entityNotAllowed", "This kind of entity cannot hold a {{type}}.", ("type", type.Id)));
        }

        var item = new RegistryItem
        {
            Id = Guid.CreateVersion7(),
            TypeCode = type.Id,
            Number = type.AllocateNumber(now),
            VerificationCode = VerificationCodes.New(),
            Holder = holder,
            Status = RegistryItemStatus.Active,
            IssuedAt = now,
            ExpiresAt = (months ?? type.ValidityMonths) is { } validity ? now.AddMonths(validity) : null,
            Data = NormalizeData(data),
            SourceApplicationId = applicationId,
            ParentItemId = parent?.Id,
            UpdatedAt = now,
        };
        item.Record(RegistryItemAction.Issued, actor, now, applicationId, null);
        return item;
    }

    /// <summary>Gives a record issued before verification codes existed its code (returns false when it has one).</summary>
    public bool EnsureVerificationCode()
    {
        if (VerificationCode is not null)
        {
            return false;
        }

        VerificationCode = VerificationCodes.New();
        return true;
    }

    /// <summary>The status as it stands now: an active record past its expiry counts as expired before the hourly run marks it.</summary>
    public RegistryItemStatus EffectiveStatus(DateTimeOffset now) =>
        Status == RegistryItemStatus.Active && ExpiresAt is { } expires && expires <= now ? RegistryItemStatus.Expired : Status;

    /// <summary>When the record reached its current status (null while it is active as issued).</summary>
    public DateTimeOffset? StatusSince(DateTimeOffset now)
    {
        if (EffectiveStatus(now) != Status)
        {
            return ExpiresAt; // expired, not yet marked
        }

        if (Status == RegistryItemStatus.Active)
        {
            return null;
        }

        DateTimeOffset? since = null;
        var previous = (RegistryItemStatus?)null;
        foreach (var e in _history.OrderBy(e => e.At))
        {
            if (e.Status == Status && previous != Status)
            {
                since = e.At;
            }

            previous = e.Status;
        }

        return since;
    }

    /// <summary>Extends validity from the later of now and the current expiry.</summary>
    public Result Renew(int months, Guid? applicationId, string actor, DateTimeOffset now)
    {
        if (Status is RegistryItemStatus.Revoked or RegistryItemStatus.Cancelled)
        {
            return RegistryItemErrors.Ended(Status);
        }

        if (months is < 1 or > 1200)
        {
            return Error.Invalid("Registry.InvalidRenewal", "months", Message.Of("itemType.validity", "Use 1 to 1200 months."));
        }

        var from = ExpiresAt is { } expires && expires > now ? expires : now;
        (ExpiresAt, Status, RemindersSent) = (from.AddMonths(months), RegistryItemStatus.Active, []);
        Record(RegistryItemAction.Renewed, actor, now, applicationId, null);
        return Result.Success();
    }

    public Result Amend(string data, ItemHolder? holder, Guid? applicationId, string actor, DateTimeOffset now)
    {
        if (Status is RegistryItemStatus.Revoked or RegistryItemStatus.Cancelled or RegistryItemStatus.Expired)
        {
            return RegistryItemErrors.Ended(Status);
        }

        Data = NormalizeData(data);
        Holder = holder ?? Holder;
        Record(RegistryItemAction.Amended, actor, now, applicationId, null);
        return Result.Success();
    }

    public Result ChangeStatus(RegistryItemStatus status, string? note, Guid? applicationId, string actor, DateTimeOffset now)
    {
        var allowed = (Status, status) switch
        {
            (RegistryItemStatus.Active, RegistryItemStatus.Suspended) => RegistryItemAction.Suspended,
            (RegistryItemStatus.Suspended, RegistryItemStatus.Active) => RegistryItemAction.Resumed,
            (RegistryItemStatus.Active or RegistryItemStatus.Suspended or RegistryItemStatus.Expired, RegistryItemStatus.Revoked) => RegistryItemAction.Revoked,
            (RegistryItemStatus.Active or RegistryItemStatus.Suspended or RegistryItemStatus.Expired, RegistryItemStatus.Cancelled) => RegistryItemAction.Cancelled,
            _ => (RegistryItemAction?)null,
        };
        if (allowed is not { } action)
        {
            return Error.Conflict("Registry.InvalidStatusChange", $"An item cannot move from {Status} to {status}.");
        }

        Status = status;
        Record(action, actor, now, applicationId, note);
        return Result.Success();
    }

    /// <summary>Marks the item expired once its validity has passed (scheduled job; idempotent).</summary>
    public bool ExpireIfDue(DateTimeOffset now)
    {
        if (Status != RegistryItemStatus.Active || ExpiresAt is not { } expires || expires > now)
        {
            return false;
        }

        Status = RegistryItemStatus.Expired;
        Record(RegistryItemAction.Expired, "system", now, null, null);
        return true;
    }

    private void Record(RegistryItemAction action, string actor, DateTimeOffset now, Guid? applicationId, string? note)
    {
        UpdatedAt = now;
        _history.Add(new RegistryItemEvent(Guid.CreateVersion7(), Id, action, Status, ExpiresAt, Data, now, actor, applicationId, note));
        Raise(new RegistryItemChangedDomainEvent(Id, action, now));
    }

    private static string NormalizeData(string? data)
    {
        var json = string.IsNullOrWhiteSpace(data) ? "{}" : data.Trim();
        return json.StartsWith('{') ? json : throw new ArgumentException("Registry item data must be a JSON object.", nameof(data));
    }
}

public enum RegistryItemAction
{
    Issued,
    Renewed,
    Amended,
    Suspended,
    Resumed,
    Revoked,
    Cancelled,
    Expired,
}

/// <summary>One entry of an item's history, with the status, validity and data right after it.</summary>
public sealed record RegistryItemEvent(
    Guid Id,
    Guid ItemId,
    RegistryItemAction Action,
    RegistryItemStatus Status,
    DateTimeOffset? ExpiresAt,
    string Data,
    DateTimeOffset At,
    string By,
    Guid? ApplicationId,
    string? Note);

public sealed record RegistryItemChangedDomainEvent(Guid ItemId, RegistryItemAction Action, DateTimeOffset OccurredAt) : DomainEvent(OccurredAt);

public static class RegistryItemErrors
{
    public static Error NotFound(Guid id) => Error.NotFound("Registry.ItemNotFound", $"Registry item {id} was not found.");

    public static Error TypeNotFound(string code) => Error.NotFound("Registry.TypeNotFound", $"Registry item type '{code}' was not found.");

    public static Error Ended(RegistryItemStatus status) => Error.Conflict("Registry.ItemEnded", $"The item is {status} and cannot be changed this way.");
}
