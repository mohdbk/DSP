using Dsp.Platform.Application.Abstractions;
using Dsp.Platform.Application.Messaging;
using Dsp.Platform.Domain;
using Dsp.Platform.Infrastructure.Messaging;
using Microsoft.EntityFrameworkCore;

namespace Dsp.Platform.Infrastructure.Persistence;

/// <summary>
/// Base DbContext for every service database. On save it:
/// 1. dispatches domain events raised by aggregates (handlers may change more state or publish integration events), then
/// 2. commits entity changes and the module's outbox (integration events, see <see cref="OutboxRecord"/>) in a single transaction.
/// </summary>
public abstract class DspDbContext(DbContextOptions options, IDomainEventDispatcher domainEventDispatcher)
    : DbContext(options), IUnitOfWork
{
    private const int MaxDispatchRounds = 10;

    public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        for (var round = 0; round < MaxDispatchRounds; round++)
        {
            var events = ChangeTracker.Entries<IHasDomainEvents>()
                .SelectMany(e =>
                {
                    var raised = e.Entity.DomainEvents.ToList();
                    e.Entity.ClearDomainEvents();
                    return raised;
                })
                .ToList();

            if (events.Count == 0)
            {
                var queued = ChangeTracker.Entries<OutboxRecord>().Any(e => e.State == EntityState.Added);
                var saved = await base.SaveChangesAsync(cancellationToken);
                if (queued)
                {
                    OutboxSignal.Notify(GetType()); // publish now rather than at the next poll
                }

                return saved;
            }

            await domainEventDispatcher.DispatchAsync(events, cancellationToken);
        }

        throw new InvalidOperationException($"Domain events kept cascading after {MaxDispatchRounds} rounds.");
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Publishing: the module's own outbox (dispatched by OutboxDispatcher).
        modelBuilder.Entity<OutboxRecord>(b =>
        {
            b.ToTable("DspOutbox");
            b.HasKey(o => o.Id);
            b.Property(o => o.MessageType).HasMaxLength(400);
            b.Property(o => o.Payload).HasColumnType("nvarchar(max)");
            b.Property(o => o.LastError).HasMaxLength(2000);
            b.HasIndex(o => new { o.SentAt, o.LockedUntil, o.Id });
        });

        // Consuming: the module's inbox (each message handled once per handler, see InboxHandler).
        modelBuilder.Entity<InboxRecord>(b =>
        {
            b.ToTable("DspInbox");
            b.HasKey(i => new { i.MessageId, i.Handler });
            b.Property(i => i.MessageId).HasMaxLength(200);
            b.Property(i => i.Handler).HasMaxLength(300);
            b.HasIndex(i => i.ProcessedAt);
        });

        modelBuilder.ApplyConfigurationsFromAssembly(GetType().Assembly);
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<string>().HaveMaxLength(500);
        configurationBuilder.Properties<decimal>().HavePrecision(18, 2);
    }
}
