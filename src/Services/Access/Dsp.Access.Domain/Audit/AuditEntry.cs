using Dsp.Platform.Domain;

namespace Dsp.Access.Domain.Audit;

/// <summary>
/// What every audit record holds, in the log and in its archive: who, through which use case, when, from where, and
/// what changed.
/// </summary>
public abstract class AuditRecord
{
    public Guid Id { get; protected set; }
    public DateTimeOffset At { get; protected set; }
    public string Module { get; protected set; } = null!;
    public string? Action { get; protected set; }

    /// <summary>"staff", "citizen" or "system".</summary>
    public string ActorKind { get; protected set; } = null!;
    public string? ActorId { get; protected set; }

    /// <summary>The actor's name per language (JSON), for display.</summary>
    public string? ActorName { get; protected set; }

    /// <summary>All the actor's names in one text, for search.</summary>
    public string? ActorSearch { get; protected set; }

    public string? ClientAddress { get; protected set; }
    public string? TraceId { get; protected set; }

    /// <summary>" Entity:key " for every changed record, for "everything that happened to this record" filters.</summary>
    public string Subjects { get; protected set; } = null!;

    public int ChangeCount { get; protected set; }

    /// <summary>The changes with old and new values (JSON).</summary>
    public string Changes { get; protected set; } = null!;
}

/// <summary>
/// One saved change anywhere on the platform, as its module reported it. Append-only: entries are never edited; the
/// retention policy (<see cref="AuditRetention"/>) moves old ones to the archive.
/// </summary>
[NotAudited]
public sealed class AuditEntry : AuditRecord
{
    private AuditEntry() { } // EF Core

    public static AuditEntry Record(
        Guid id, DateTimeOffset at, string module, string? action,
        string actorKind, string? actorId, IReadOnlyDictionary<string, string>? actorName,
        string? clientAddress, string? traceId,
        IReadOnlyCollection<(string Entity, string? Key)> subjects, string changes) => new()
    {
        Id = id,
        At = at,
        Module = Cut(module, 50)!,
        Action = Cut(action, 150),
        ActorKind = Cut(actorKind, 20)!,
        ActorId = Cut(actorId, 256),
        ActorName = actorName is { Count: > 0 } ? System.Text.Json.JsonSerializer.Serialize(actorName) : null,
        ActorSearch = actorName is { Count: > 0 } ? Cut(string.Join(" | ", actorName.Values), 500) : null,
        ClientAddress = Cut(clientAddress, 64),
        TraceId = Cut(traceId, 64),
        Subjects = Cut(" " + string.Join(" ", subjects.Select(s => s.Key is null ? s.Entity : $"{s.Entity}:{s.Key}").Distinct()) + " ", 4000)!,
        ChangeCount = subjects.Count,
        Changes = changes,
    };

    private static string? Cut(string? value, int max) => value is { Length: > 0 } && value.Length > max ? value[..max] : value;
}
