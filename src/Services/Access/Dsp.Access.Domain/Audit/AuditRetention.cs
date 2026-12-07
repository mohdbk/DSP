using Dsp.Platform.Domain;

namespace Dsp.Access.Domain.Audit;

/// <summary>
/// How long the audit log keeps entries (one policy, id "default", edited in the back office). Entries older than
/// <see cref="KeepYears"/> move to the archive; when <see cref="ArchiveYears"/> is set, archived entries are deleted
/// once they are older than both periods together. Without it the archive keeps them for good.
/// </summary>
public sealed class AuditRetention : AggregateRoot<string>
{
    public const string DefaultId = "default";
    public const int DefaultKeepYears = 7;
    public const int MaxYears = 50;

    private AuditRetention() { } // EF Core

    /// <summary>Years an entry stays in the live log before it moves to the archive.</summary>
    public int KeepYears { get; private set; } = DefaultKeepYears;

    /// <summary>Years an entry then stays in the archive before it is deleted; null keeps it for good.</summary>
    public int? ArchiveYears { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }
    public string UpdatedBy { get; private set; } = null!;

    public static AuditRetention CreateDefault(DateTimeOffset now) => new()
    {
        Id = DefaultId,
        KeepYears = DefaultKeepYears,
        ArchiveYears = null,
        UpdatedAt = now,
        UpdatedBy = "seed",
    };

    public Result Update(int keepYears, int? archiveYears, string updatedBy, DateTimeOffset now)
    {
        var errors = new FieldErrors();
        if (keepYears is < 1 or > MaxYears)
        {
            errors.Add("keepYears", "audit.keepYears", "Keep entries in the log for 1 to {{max}} years.", ("max", MaxYears));
        }

        if (archiveYears is < 1 or > MaxYears)
        {
            errors.Add("archiveYears", "audit.archiveYears", "Keep archived entries for 1 to {{max}} years, or leave it empty to keep them for good.", ("max", MaxYears));
        }

        if (errors.Any)
        {
            return errors.ToError("Audit.InvalidRetention");
        }

        KeepYears = keepYears;
        ArchiveYears = archiveYears;
        UpdatedAt = now;
        UpdatedBy = updatedBy;
        return Result.Success();
    }

    /// <summary>Entries recorded before this move to the archive.</summary>
    public DateTimeOffset ArchiveBefore(DateTimeOffset now) => now.AddYears(-KeepYears);

    /// <summary>Archived entries recorded before this are deleted; null when the archive keeps them for good.</summary>
    public DateTimeOffset? DeleteBefore(DateTimeOffset now) => ArchiveYears is { } years ? now.AddYears(-(KeepYears + years)) : null;
}

/// <summary>The last run of the retention job (not audited: it changes every day; the moves themselves are audited).</summary>
[NotAudited]
public sealed class AuditRetentionRun
{
    private AuditRetentionRun() { } // EF Core

    public string Id { get; private set; } = AuditRetention.DefaultId;
    public DateTimeOffset RanAt { get; private set; }
    public int Archived { get; private set; }
    public int Deleted { get; private set; }

    public static AuditRetentionRun Create() => new();

    public void Record(DateTimeOffset at, int archived, int deleted)
    {
        RanAt = at;
        Archived = archived;
        Deleted = deleted;
    }
}
