using System.Text.Json;
using Dsp.Access.Domain.Audit;
using Dsp.Contracts.Audit;
using Dsp.Platform.Application.Lists;
using Dsp.Platform.Application.Messaging;
using Dsp.Platform.Domain;

namespace Dsp.Access.Application.Audit;

public interface IAuditStore
{
    IQueryable<AuditEntry> Query();

    IQueryable<ArchivedAuditEntry> QueryArchive();

    Task<AuditEntry?> GetAsync(Guid id, CancellationToken cancellationToken);

    Task<ArchivedAuditEntry?> GetArchivedAsync(Guid id, CancellationToken cancellationToken);

    Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken);

    void Add(AuditEntry entry);

    Task SaveAsync(CancellationToken cancellationToken);
}

public sealed record AuditActorDto(string Kind, string? Id, IReadOnlyDictionary<string, string>? Name);

public sealed record AuditEntryDto(
    Guid Id, DateTimeOffset At, string Module, string? Action, AuditActorDto Actor, string? ClientAddress, int ChangeCount,
    IReadOnlyList<string> Subjects);

public sealed record AuditEntryDetailDto(
    Guid Id, DateTimeOffset At, string Module, string? Action, AuditActorDto Actor, string? ClientAddress, string? TraceId,
    IReadOnlyList<AuditChange> Changes);

/// <summary>Sortable / filterable fields of the audit log (all translated to SQL).</summary>
public static class AuditLists
{
    /// <summary>The same fields for the live log and its archive.</summary>
    public static readonly ListSpec<AuditRecord> Entries = new ListSpec<AuditRecord>()
        .Search((q, text) => q.Where(e => (e.ActorSearch != null && e.ActorSearch.Contains(text)) || (e.ActorId != null && e.ActorId.Contains(text))
            || (e.Action != null && e.Action.Contains(text)) || e.Subjects.Contains(text)))
        .Sort("at", e => e.At)
        .Sort("module", e => e.Module)
        .DefaultSort("-at")
        .FilterIn("module", e => e.Module)
        .FilterIn("actorKind", e => e.ActorKind)
        .FilterIn("action", e => e.Action)
        .Filter("actorId", (q, values) => q.Where(e => e.ActorId != null && values.Contains(e.ActorId)))
        // f.subject=ServiceApplication:<id> (everything that happened to one record) or f.subject=<id> (any record with that id)
        .Filter("subject", (q, values) =>
        {
            var subject = values[0].Contains(':') ? $" {values[0]} " : $":{values[0]} ";
            return q.Where(e => e.Subjects.Contains(subject));
        })
        .RangeDate("at", e => e.At)
        .Facet("module", e => e.Module)
        .Facet("actorKind", e => e.ActorKind);
}

/// <param name="Archive">Search the archive (entries moved out of the log by the retention policy) instead of the log.</param>
public sealed record SearchAuditQuery(ListRequest List, bool Archive = false) : IQuery<ListPage<AuditEntryDto>>;

internal sealed class SearchAuditHandler(IAuditStore store, IListExecutor lists) : IQueryHandler<SearchAuditQuery, ListPage<AuditEntryDto>>
{
    public async Task<Result<ListPage<AuditEntryDto>>> Handle(SearchAuditQuery query, CancellationToken cancellationToken)
    {
        IQueryable<AuditRecord> source = query.Archive ? store.QueryArchive() : store.Query();
        var page = await lists.ExecuteAsync(source, AuditLists.Entries, query.List,
            e => new { e.Id, e.At, e.Module, e.Action, e.ActorKind, e.ActorId, e.ActorName, e.ClientAddress, e.ChangeCount, e.Subjects }, cancellationToken);
        return page.IsFailure ? page.Error : page.Value.Map(e => new AuditEntryDto(
            e.Id, e.At, e.Module, e.Action, AuditMapping.Actor(e.ActorKind, e.ActorId, e.ActorName), e.ClientAddress, e.ChangeCount,
            [.. e.Subjects.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(5)]));
    }
}

public sealed record GetAuditEntryQuery(Guid Id, bool Archive = false) : IQuery<AuditEntryDetailDto>;

internal sealed class GetAuditEntryHandler(IAuditStore store) : IQueryHandler<GetAuditEntryQuery, AuditEntryDetailDto>
{
    public async Task<Result<AuditEntryDetailDto>> Handle(GetAuditEntryQuery query, CancellationToken cancellationToken)
    {
        AuditRecord? found = query.Archive ? await store.GetArchivedAsync(query.Id, cancellationToken) : await store.GetAsync(query.Id, cancellationToken);
        if (found is not { } e)
        {
            return Error.NotFound("Audit.NotFound", $"Audit entry '{query.Id}' was not found.");
        }

        return new AuditEntryDetailDto(e.Id, e.At, e.Module, e.Action, AuditMapping.Actor(e.ActorKind, e.ActorId, e.ActorName), e.ClientAddress, e.TraceId,
            JsonSerializer.Deserialize<List<AuditChange>>(e.Changes, AuditMapping.Json) ?? []);
    }
}

/// <summary>Keeps a change reported by any module (once: redeliveries carry the same id).</summary>
public sealed record RecordAuditCommand(AuditRecorded Entry) : ICommand<Unit>;

internal sealed class RecordAuditHandler(IAuditStore store) : ICommandHandler<RecordAuditCommand, Unit>
{
    public async Task<Result<Unit>> Handle(RecordAuditCommand command, CancellationToken cancellationToken)
    {
        var m = command.Entry;
        if (await store.ExistsAsync(m.Id, cancellationToken))
        {
            return Unit.Value;
        }

        store.Add(AuditEntry.Record(m.Id, m.At, m.Module, m.Action, m.Actor.Kind, m.Actor.Id, m.Actor.Name, m.ClientAddress, m.TraceId,
            [.. m.Changes.Select(c => (c.Entity, c.Key))], JsonSerializer.Serialize(m.Changes, AuditMapping.Json)));
        await store.SaveAsync(cancellationToken);
        return Unit.Value;
    }
}

internal static class AuditMapping
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static AuditActorDto Actor(string kind, string? id, string? name) =>
        new(kind, id, name is null ? null : JsonSerializer.Deserialize<Dictionary<string, string>>(name));
}
