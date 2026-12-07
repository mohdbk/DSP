using System.Text.Json;
using Dsp.Access.Domain.Audit;
using Dsp.Contracts.Audit;
using Dsp.Platform.Application.Abstractions;
using Dsp.Platform.Application.Messaging;
using Dsp.Platform.Domain;

namespace Dsp.Access.Application.Audit;

public interface IAuditRetentionStore
{
    /// <summary>The policy (created with the defaults when none is stored).</summary>
    Task<AuditRetention> GetOrCreateAsync(CancellationToken cancellationToken);

    Task<AuditRetentionRun?> GetLastRunAsync(CancellationToken cancellationToken);

    void Add(AuditRetentionRun run);

    /// <summary>Moves up to <paramref name="batch"/> log entries recorded before <paramref name="before"/> to the archive, in one statement.</summary>
    Task<int> ArchiveAsync(DateTimeOffset before, DateTimeOffset now, int batch, CancellationToken cancellationToken);

    /// <summary>Deletes up to <paramref name="batch"/> archived entries recorded before <paramref name="before"/>.</summary>
    Task<int> DeleteArchivedAsync(DateTimeOffset before, int batch, CancellationToken cancellationToken);

    Task<AuditCounts> CountAsync(CancellationToken cancellationToken);
}

public sealed record AuditCounts(int Live, int Archived, DateTimeOffset? OldestLiveAt, DateTimeOffset? OldestArchivedAt);

public sealed record AuditRetentionRunDto(DateTimeOffset RanAt, int Archived, int Deleted);

public sealed record AuditRetentionDto(
    int KeepYears, int? ArchiveYears, DateTimeOffset UpdatedAt, string UpdatedBy, AuditRetentionRunDto? LastRun, AuditCounts Counts);

public sealed record AuditRetentionInput(int? KeepYears, int? ArchiveYears);

public sealed record GetAuditRetentionQuery : IQuery<AuditRetentionDto>;

internal sealed class GetAuditRetentionHandler(IAuditRetentionStore store) : IQueryHandler<GetAuditRetentionQuery, AuditRetentionDto>
{
    public async Task<Result<AuditRetentionDto>> Handle(GetAuditRetentionQuery query, CancellationToken cancellationToken) =>
        AuditRetentionMapping.ToDto(await store.GetOrCreateAsync(cancellationToken), await store.GetLastRunAsync(cancellationToken), await store.CountAsync(cancellationToken));
}

public sealed record UpdateAuditRetentionCommand(AuditRetentionInput Input) : ICommand<AuditRetentionDto>;

internal sealed class UpdateAuditRetentionHandler(IAuditRetentionStore store, ICurrentUser user, IUnitOfWork unitOfWork, TimeProvider clock)
    : ICommandHandler<UpdateAuditRetentionCommand, AuditRetentionDto>
{
    public async Task<Result<AuditRetentionDto>> Handle(UpdateAuditRetentionCommand command, CancellationToken cancellationToken)
    {
        var policy = await store.GetOrCreateAsync(cancellationToken);
        var result = policy.Update(command.Input.KeepYears ?? 0, command.Input.ArchiveYears, user.UserId, clock.GetUtcNow());
        if (result.IsFailure)
        {
            return result.Error;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return AuditRetentionMapping.ToDto(policy, await store.GetLastRunAsync(cancellationToken), await store.CountAsync(cancellationToken));
    }
}

/// <summary>
/// Applies the policy: moves entries past the log period to the archive and deletes archived entries past the archive
/// period, in batches. Records what it moved in the audit log itself (as the system) and keeps the last run.
/// Safe on several instances: each row is moved or deleted by one statement.
/// </summary>
public sealed record ApplyAuditRetentionCommand : ICommand<AuditRetentionRunDto>;

internal sealed class ApplyAuditRetentionHandler(IAuditRetentionStore retention, IAuditStore audit, IUnitOfWork unitOfWork, TimeProvider clock)
    : ICommandHandler<ApplyAuditRetentionCommand, AuditRetentionRunDto>
{
    private const int Batch = 5000;

    public async Task<Result<AuditRetentionRunDto>> Handle(ApplyAuditRetentionCommand command, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var policy = await retention.GetOrCreateAsync(cancellationToken);
        var archiveBefore = policy.ArchiveBefore(now);
        var deleteBefore = policy.DeleteBefore(now);

        var archived = 0;
        int moved;
        do
        {
            moved = await retention.ArchiveAsync(archiveBefore, now, Batch, cancellationToken);
            archived += moved;
        }
        while (moved == Batch);

        var deleted = 0;
        if (deleteBefore is { } before)
        {
            int removed;
            do
            {
                removed = await retention.DeleteArchivedAsync(before, Batch, cancellationToken);
                deleted += removed;
            }
            while (removed == Batch);
        }

        if (archived > 0 || deleted > 0)
        {
            List<AuditField> fields =
            [
                new("archived", null, archived.ToString(System.Globalization.CultureInfo.InvariantCulture)),
                new("archivedBefore", null, archiveBefore.ToString("O")),
            ];
            if (deleteBefore is { } d)
            {
                fields.Add(new("deleted", null, deleted.ToString(System.Globalization.CultureInfo.InvariantCulture)));
                fields.Add(new("deletedBefore", null, d.ToString("O")));
            }

            List<AuditChange> changes = [new("AuditRetention", AuditRetention.DefaultId, "Modified", fields)];
            audit.Add(AuditEntry.Record(Guid.CreateVersion7(now), now, "access", "access.apply-audit-retention", "system", null, null, null, null,
                [("AuditRetention", AuditRetention.DefaultId)], JsonSerializer.Serialize(changes, AuditMapping.Json)));
        }

        var run = await retention.GetLastRunAsync(cancellationToken);
        if (run is null)
        {
            run = AuditRetentionRun.Create();
            retention.Add(run);
        }

        run.Record(now, archived, deleted);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return new AuditRetentionRunDto(now, archived, deleted);
    }
}

internal static class AuditRetentionMapping
{
    public static AuditRetentionDto ToDto(AuditRetention p, AuditRetentionRun? run, AuditCounts counts) =>
        new(p.KeepYears, p.ArchiveYears, p.UpdatedAt, p.UpdatedBy, run is null ? null : new AuditRetentionRunDto(run.RanAt, run.Archived, run.Deleted), counts);
}
