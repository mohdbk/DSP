using Dsp.Payments.Application.Payments;
using Dsp.Payments.Domain.Payments;
using Dsp.Platform.Application.Messaging;
using Dsp.Platform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dsp.Payments.Infrastructure.Persistence;

public sealed class PaymentsDbContext(DbContextOptions<PaymentsDbContext> options, IDomainEventDispatcher dispatcher)
    : DspDbContext(options, dispatcher)
{
    public DbSet<Payment> Payments => Set<Payment>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("payments");
        base.OnModelCreating(modelBuilder);
    }
}

internal sealed class PaymentConfiguration : IEntityTypeConfiguration<Payment>
{
    public void Configure(EntityTypeBuilder<Payment> builder)
    {
        builder.ToTable("Payments");
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).ValueGeneratedNever();
        builder.HasIndex(p => p.ApplicationId).IsUnique(); // one payment per application (idempotency guard)
        builder.Property(p => p.ApplicationReference).HasMaxLength(30);
        builder.Property(p => p.PayerId).HasMaxLength(200);
        builder.Property(p => p.ServiceCode).HasMaxLength(50);
        builder.Property(p => p.Currency).HasMaxLength(3).IsFixedLength();
        builder.Property(p => p.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(p => p.TransactionReference).HasMaxLength(100);
        builder.Property(p => p.FailureReason).HasMaxLength(500);
    }
}

internal sealed class PaymentRepository(PaymentsDbContext db) : IPaymentRepository
{
    public async Task<Payment?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        db.Payments.Local.FirstOrDefault(p => p.Id == id) ?? await db.Payments.FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

    public async Task<Payment?> GetByApplicationAsync(Guid applicationId, CancellationToken cancellationToken) =>
        db.Payments.Local.FirstOrDefault(p => p.ApplicationId == applicationId)
        ?? await db.Payments.FirstOrDefaultAsync(p => p.ApplicationId == applicationId, cancellationToken);

    public void Add(Payment payment) => db.Payments.Add(payment);
}
