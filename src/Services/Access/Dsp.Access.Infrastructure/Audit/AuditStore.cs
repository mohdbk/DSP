using Dsp.Access.Application.Audit;
using Dsp.Access.Domain.Audit;
using Dsp.Access.Infrastructure.Persistence;
using Dsp.Contracts.Audit;
using Dsp.Platform.Application.Messaging;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Dsp.Access.Infrastructure.Audit;

internal sealed class AuditStore(AccessDbContext db) : IAuditStore
{
    public IQueryable<AuditEntry> Query() => db.AuditEntries.AsNoTracking();

    public IQueryable<ArchivedAuditEntry> QueryArchive() => db.AuditArchive.AsNoTracking();

    public Task<AuditEntry?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        db.AuditEntries.AsNoTracking().FirstOrDefaultAsync(e => e.Id == id, cancellationToken);

    public Task<ArchivedAuditEntry?> GetArchivedAsync(Guid id, CancellationToken cancellationToken) =>
        db.AuditArchive.AsNoTracking().FirstOrDefaultAsync(e => e.Id == id, cancellationToken);

    public Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken) => db.AuditEntries.AnyAsync(e => e.Id == id, cancellationToken);

    public void Add(AuditEntry entry) => db.AuditEntries.Add(entry);

    public Task SaveAsync(CancellationToken cancellationToken) => db.SaveChangesAsync(cancellationToken);
}

/// <summary>Every module's changes arrive here (the Access module keeps the platform's audit log).</summary>
internal sealed class AuditRecordedConsumer(ICommandHandler<RecordAuditCommand, Unit> handler) : IIntegrationEventHandler<AuditRecorded>
{
    public async Task HandleAsync(AuditRecorded message, CancellationToken cancellationToken) =>
        await handler.Handle(new RecordAuditCommand(message), cancellationToken);
}

internal sealed class AuditRetentionStore(AccessDbContext db, TimeProvider clock) : IAuditRetentionStore
{
    public async Task<AuditRetention> GetOrCreateAsync(CancellationToken cancellationToken)
    {
        if (db.AuditRetention.Local.FirstOrDefault() is { } local)
        {
            return local;
        }

        if (await db.AuditRetention.FirstOrDefaultAsync(p => p.Id == AuditRetention.DefaultId, cancellationToken) is { } stored)
        {
            return stored;
        }

        var created = AuditRetention.CreateDefault(clock.GetUtcNow());
        db.AuditRetention.Add(created);
        return created;
    }

    public async Task<AuditRetentionRun?> GetLastRunAsync(CancellationToken cancellationToken) =>
        db.AuditRetentionRuns.Local.FirstOrDefault() ?? await db.AuditRetentionRuns.FirstOrDefaultAsync(r => r.Id == AuditRetention.DefaultId, cancellationToken);

    public void Add(AuditRetentionRun run) => db.AuditRetentionRuns.Add(run);

    // One statement per batch: each row leaves the log and enters the archive together, so concurrent runs cannot copy a row twice.
    public Task<int> ArchiveAsync(DateTimeOffset before, DateTimeOffset now, int batch, CancellationToken cancellationToken) =>
        db.Database.ExecuteSqlInterpolatedAsync($"""
            DELETE TOP ({batch}) FROM [access].[AuditEntries]
            OUTPUT DELETED.[Id], DELETED.[At], DELETED.[Module], DELETED.[Action], DELETED.[ActorKind], DELETED.[ActorId], DELETED.[ActorName],
                   DELETED.[ActorSearch], DELETED.[ClientAddress], DELETED.[TraceId], DELETED.[Subjects], DELETED.[ChangeCount], DELETED.[Changes], {now}
            INTO [access].[AuditArchive] ([Id], [At], [Module], [Action], [ActorKind], [ActorId], [ActorName],
                   [ActorSearch], [ClientAddress], [TraceId], [Subjects], [ChangeCount], [Changes], [ArchivedAt])
            WHERE [At] < {before}
            """, cancellationToken);

    public Task<int> DeleteArchivedAsync(DateTimeOffset before, int batch, CancellationToken cancellationToken) =>
        db.Database.ExecuteSqlInterpolatedAsync($"DELETE TOP ({batch}) FROM [access].[AuditArchive] WHERE [At] < {before}", cancellationToken);

    public async Task<AuditCounts> CountAsync(CancellationToken cancellationToken) => new(
        await db.AuditEntries.CountAsync(cancellationToken),
        await db.AuditArchive.CountAsync(cancellationToken),
        await db.AuditEntries.MinAsync(e => (DateTimeOffset?)e.At, cancellationToken),
        await db.AuditArchive.MinAsync(e => (DateTimeOffset?)e.At, cancellationToken));
}

/// <summary>
/// Applies the audit retention policy once a day (checked every hour; a run within the last 20 hours is enough, so
/// several instances or restarts do not repeat it).
/// </summary>
internal sealed class AuditRetentionService(IServiceScopeFactory scopes, TimeProvider clock, ILogger<AuditRetentionService> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromHours(1);
    private static readonly TimeSpan MinGap = TimeSpan.FromHours(20);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Let the host finish starting (migrations, seeding) before the first check.
        await Task.Delay(TimeSpan.FromMinutes(1), clock, stoppingToken);
        using var timer = new PeriodicTimer(Interval, clock);
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var last = await scope.ServiceProvider.GetRequiredService<IAuditRetentionStore>().GetLastRunAsync(stoppingToken);
                if (last is not null && clock.GetUtcNow() - last.RanAt < MinGap)
                {
                    continue;
                }

                var run = await scope.ServiceProvider.GetRequiredService<ICommandHandler<ApplyAuditRetentionCommand, AuditRetentionRunDto>>()
                    .Handle(new ApplyAuditRetentionCommand(), stoppingToken);
                if (run.IsSuccess && (run.Value.Archived > 0 || run.Value.Deleted > 0))
                {
                    logger.LogInformation("Audit retention: {Archived} entr(ies) archived, {Deleted} deleted", run.Value.Archived, run.Value.Deleted);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Audit retention run failed");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}

internal static class AuditColumns
{
    /// <summary>The log and its archive share their columns and indexes.</summary>
    public static void Configure<T>(EntityTypeBuilder<T> builder)
        where T : AuditRecord
    {
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();
        builder.Property(e => e.Module).HasMaxLength(50);
        builder.Property(e => e.Action).HasMaxLength(150);
        builder.Property(e => e.ActorKind).HasMaxLength(20);
        builder.Property(e => e.ActorId).HasMaxLength(256);
        builder.Property(e => e.ActorName).HasColumnType("nvarchar(max)");
        builder.Property(e => e.ActorSearch).HasMaxLength(500);
        builder.Property(e => e.ClientAddress).HasMaxLength(64);
        builder.Property(e => e.TraceId).HasMaxLength(64);
        builder.Property(e => e.Subjects).HasMaxLength(4000);
        builder.Property(e => e.Changes).HasColumnType("nvarchar(max)");
        builder.HasIndex(e => e.At);
        builder.HasIndex(e => new { e.ActorId, e.At });
        builder.HasIndex(e => new { e.Module, e.At });
    }
}

internal sealed class ArchivedAuditEntryConfiguration : IEntityTypeConfiguration<ArchivedAuditEntry>
{
    public void Configure(EntityTypeBuilder<ArchivedAuditEntry> builder)
    {
        builder.ToTable("AuditArchive");
        AuditColumns.Configure(builder);
    }
}

internal sealed class AuditRetentionConfiguration : IEntityTypeConfiguration<AuditRetention>
{
    public void Configure(EntityTypeBuilder<AuditRetention> builder)
    {
        builder.ToTable("AuditRetention");
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).HasMaxLength(20);
        builder.Property(p => p.UpdatedBy).HasMaxLength(256);
    }
}

internal sealed class AuditRetentionRunConfiguration : IEntityTypeConfiguration<AuditRetentionRun>
{
    public void Configure(EntityTypeBuilder<AuditRetentionRun> builder)
    {
        builder.ToTable("AuditRetentionRuns");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).HasMaxLength(20);
    }
}

internal sealed class AuditEntryConfiguration : IEntityTypeConfiguration<AuditEntry>
{
    public void Configure(EntityTypeBuilder<AuditEntry> builder)
    {
        builder.ToTable("AuditEntries");
        AuditColumns.Configure(builder);
    }
}
