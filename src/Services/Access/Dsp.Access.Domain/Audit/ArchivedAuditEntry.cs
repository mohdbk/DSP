using Dsp.Platform.Domain;

namespace Dsp.Access.Domain.Audit;

/// <summary>
/// An audit entry moved out of the live log by the retention policy: kept read-only, searchable from the back office,
/// and deleted only if the policy says how long the archive keeps entries. Rows are moved by the database in one
/// statement, never created one by one.
/// </summary>
[NotAudited]
public sealed class ArchivedAuditEntry : AuditRecord
{
    private ArchivedAuditEntry() { } // EF Core

    public DateTimeOffset ArchivedAt { get; private set; }
}
