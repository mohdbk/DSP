using Dsp.Access.Application.Audit;
using Dsp.Access.Domain.Audit;
using Dsp.Access.Infrastructure.Persistence;
using Dsp.Contracts.Audit;
using Dsp.Platform.Application.Messaging;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dsp.Access.Infrastructure.Audit;

internal sealed class AuditStore(AccessDbContext db) : IAuditStore
{
    public IQueryable<AuditEntry> Query() => db.AuditEntries.AsNoTracking();

    public Task<AuditEntry?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        db.AuditEntries.AsNoTracking().FirstOrDefaultAsync(e => e.Id == id, cancellationToken);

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

internal sealed class AuditEntryConfiguration : IEntityTypeConfiguration<AuditEntry>
{
    public void Configure(EntityTypeBuilder<AuditEntry> builder)
    {
        builder.ToTable("AuditEntries");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();
        builder.Property(e => e.Module).HasMaxLength(50);
        builder.Property(e => e.Action).HasMaxLength(150);
        builder.Property(e => e.ActorKind).HasMaxLength(20);
        builder.Property(e => e.ActorId).HasMaxLength(256);
        builder.Property(e => e.ActorName).HasColumnType("nvarchar(max)");
        builder.Property(e => e.ClientAddress).HasMaxLength(64);
        builder.Property(e => e.TraceId).HasMaxLength(64);
        builder.Property(e => e.Subjects).HasMaxLength(4000);
        builder.Property(e => e.Changes).HasColumnType("nvarchar(max)");
        builder.HasIndex(e => e.At);
        builder.HasIndex(e => new { e.ActorId, e.At });
        builder.HasIndex(e => new { e.Module, e.At });
    }
}
