using Dsp.Platform.Domain;
using Dsp.Platform.Domain.Localization;

namespace Dsp.Access.Domain.Staff;

/// <summary>How a staff member got into the directory.</summary>
public enum StaffSource
{
    /// <summary>Recorded the first time they signed in to the back office.</summary>
    SignIn,

    /// <summary>Added by an administrator before they signed in (so they can be picked already).</summary>
    Added,
}

/// <summary>
/// One back-office user in the staff directory: who can be picked when assigning tasks, team leaders and roles. The
/// identity provider (AD FS) stays the source of truth; the directory only remembers who has signed in, with the name,
/// email and groups their last token carried. Hidden members stay in the directory (history keeps their name) but no
/// longer appear in pickers.
/// </summary>
public sealed class StaffMember : AggregateRoot<Guid>
{
    public const int MaxIdLength = 256;

    /// <summary>A sign-in refreshes "last seen" at most this often, so the audit log is not flooded.</summary>
    public static readonly TimeSpan SeenInterval = TimeSpan.FromHours(12);

    private List<string> _groups = [];

    private StaffMember() { } // EF Core

    /// <summary>The subject identifier tasks and role assignments use (the token's user id: UPN or subject).</summary>
    public string UserId { get; private set; } = null!;

    public LocalizedText Name { get; private set; } = LocalizedText.Empty;
    public string? Email { get; private set; }
    public IReadOnlyList<string> Groups => _groups;
    public StaffSource Source { get; private set; }
    public bool IsActive { get; private set; } = true;
    public DateTimeOffset CreatedAt { get; private set; }
    public string CreatedBy { get; private set; } = null!;
    public DateTimeOffset? LastSeenAt { get; private set; }

    /// <summary>Records a staff member the first time they sign in.</summary>
    public static Result<StaffMember> FromSignIn(string userId, LocalizedText name, string? email, IEnumerable<string> groups, DateTimeOffset now)
    {
        var id = NormalizeId(userId);
        if (id is null)
        {
            return InvalidId;
        }

        return new StaffMember
        {
            Id = Guid.CreateVersion7(),
            UserId = id,
            Name = name.IsEmpty ? LocalizedText.Of(("en", id)) : name,
            Email = NormalizeEmail(email),
            _groups = NormalizeGroups(groups),
            Source = StaffSource.SignIn,
            CreatedAt = now,
            CreatedBy = id,
            LastSeenAt = now,
        };
    }

    /// <summary>Adds a staff member by hand, before their first sign-in.</summary>
    public static Result<StaffMember> Add(string userId, LocalizedText name, string? email, string actor, DateTimeOffset now)
    {
        var id = NormalizeId(userId);
        if (id is null)
        {
            return InvalidId;
        }

        if (name.IsEmpty)
        {
            return Error.Validation("Access.StaffNameRequired", "A name is required.",
                new Dictionary<string, string[]> { ["name"] = ["A name is required."] });
        }

        return new StaffMember
        {
            Id = Guid.CreateVersion7(),
            UserId = id,
            Name = name,
            Email = NormalizeEmail(email),
            Source = StaffSource.Added,
            CreatedAt = now,
            CreatedBy = actor,
        };
    }

    /// <summary>
    /// A sign-in: takes the name, email and groups the token carries now. Returns false when nothing needs saving (same
    /// details, seen recently), so an ordinary page load writes nothing.
    /// </summary>
    public bool SignedIn(LocalizedText name, string? email, IEnumerable<string> groups, DateTimeOffset now)
    {
        var changed = false;
        if (!name.IsEmpty && !Equals(name, Name))
        {
            Name = name;
            changed = true;
        }

        if (NormalizeEmail(email) is { } mail && mail != Email)
        {
            Email = mail;
            changed = true;
        }

        var normalized = NormalizeGroups(groups);
        if (!normalized.SequenceEqual(_groups, StringComparer.OrdinalIgnoreCase))
        {
            _groups = normalized;
            changed = true;
        }

        if (changed || LastSeenAt is null || now - LastSeenAt.Value >= SeenInterval)
        {
            LastSeenAt = now;
            return true;
        }

        return false;
    }

    /// <summary>Corrects the details an administrator entered (a sign-in later replaces them with the token's).</summary>
    public Result Update(LocalizedText name, string? email)
    {
        if (name.IsEmpty)
        {
            return Error.Validation("Access.StaffNameRequired", "A name is required.",
                new Dictionary<string, string[]> { ["name"] = ["A name is required."] });
        }

        Name = name;
        Email = NormalizeEmail(email);
        return Result.Success();
    }

    /// <summary>Hides the member from pickers (left the ministry, a test account) or shows them again.</summary>
    public void SetActive(bool active) => IsActive = active;

    public static string? NormalizeId(string? userId)
    {
        var id = userId?.Trim();
        return string.IsNullOrEmpty(id) || id.Length > MaxIdLength ? null : id;
    }

    private static string? NormalizeEmail(string? email)
    {
        var value = email?.Trim();
        return string.IsNullOrEmpty(value) || value.Length > 256 || !value.Contains('@') ? null : value.ToLowerInvariant();
    }

    private static List<string> NormalizeGroups(IEnumerable<string> groups) =>
        [.. groups.Select(g => g.Trim()).Where(g => g.Length is > 0 and <= 256).Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase)];

    private static Error InvalidId => Error.Validation("Access.InvalidStaffId", "A user id (1-256 characters) is required.",
        new Dictionary<string, string[]> { ["userId"] = ["A user id (1-256 characters) is required."] });
}
