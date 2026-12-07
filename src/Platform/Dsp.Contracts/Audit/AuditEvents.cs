namespace Dsp.Contracts.Audit;

/// <summary>
/// One saved change in a module (one database transaction): who made it, through which use case, and what changed. Every
/// module publishes these from its own outbox, committed with the change itself; the Access service keeps the audit log.
/// </summary>
/// <param name="Action">The use case, "{module}.{command}" (e.g. "workflow.complete-task"); null when the change was not made by a command.</param>
/// <param name="ClientAddress">The caller's network address, for changes made through the API.</param>
/// <param name="TraceId">Correlates with logs and traces.</param>
public sealed record AuditRecorded(
    Guid Id,
    DateTimeOffset At,
    string Module,
    string? Action,
    AuditActor Actor,
    string? ClientAddress,
    string? TraceId,
    IReadOnlyList<AuditChange> Changes);

/// <param name="Kind">"staff", "citizen" or "system" (timers, messages from other services).</param>
public sealed record AuditActor(string Kind, string? Id, IReadOnlyDictionary<string, string>? Name);

/// <param name="Entity">The record type, e.g. "ServiceApplication", or "ServiceApplication.StatusChange" for a part of one.</param>
/// <param name="Key">The record's id (for a part, the id of the record it belongs to).</param>
/// <param name="Operation">"Added", "Modified" or "Deleted".</param>
public sealed record AuditChange(string Entity, string? Key, string Operation, IReadOnlyList<AuditField> Fields);

/// <summary>A changed value; long values are shortened.</summary>
public sealed record AuditField(string Name, string? Old, string? New);
