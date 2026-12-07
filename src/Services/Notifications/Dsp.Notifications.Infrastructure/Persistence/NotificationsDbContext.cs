using Dsp.Notifications.Application.Notifications;
using Dsp.Notifications.Domain.Notifications;
using Dsp.Platform.Application.Messaging;
using Dsp.Platform.Domain.Localization;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Dsp.Platform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dsp.Notifications.Infrastructure.Persistence;

public sealed class NotificationsDbContext(DbContextOptions<NotificationsDbContext> options, IDomainEventDispatcher dispatcher)
    : DspDbContext(options, dispatcher)
{
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<NotificationType> NotificationTypes => Set<NotificationType>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("notifications");
        base.OnModelCreating(modelBuilder);
    }
}

internal sealed class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> builder)
    {
        builder.ToTable("Notifications");
        builder.HasKey(n => n.Id);
        builder.Property(n => n.Id).ValueGeneratedNever();
        builder.Property(n => n.RecipientUserId).HasMaxLength(200);
        builder.Property(n => n.Type).HasMaxLength(41).HasDefaultValue(NotificationType.General);
        builder.HasIndex(n => n.Type);
        builder.Property(n => n.RecipientEmail).HasMaxLength(320);
        builder.Property(n => n.RecipientMobile).HasMaxLength(20);
        var comparer = new ValueComparer<LocalizedText>((a, b) => Equals(a, b), v => v.GetHashCode(), v => LocalizedText.FromJson(v.ToJson()));
        builder.Property(n => n.Title).HasConversion(v => v.ToJson(), v => LocalizedText.FromJson(v), comparer).HasColumnType("nvarchar(max)");
        builder.Property(n => n.Body).HasConversion(v => v.ToJson(), v => LocalizedText.FromJson(v), comparer).HasColumnType("nvarchar(max)");
        builder.Property(n => n.ReferenceNumber).HasMaxLength(30);
        builder.HasIndex(n => new { n.RecipientUserId, n.CreatedAt });
    }
}

internal sealed class NotificationRepository(NotificationsDbContext db) : INotificationRepository
{
    public Task<Notification?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        db.Notifications.FirstOrDefaultAsync(n => n.Id == id, cancellationToken);

    public Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken) =>
        db.Notifications.AnyAsync(n => n.Id == id, cancellationToken);

    public IQueryable<Notification> QueryForUser(string userId) => db.Notifications.AsNoTracking().Where(n => n.RecipientUserId == userId);

    public Task MarkAllReadAsync(string userId, DateTimeOffset now, CancellationToken cancellationToken) =>
        db.Notifications.Where(n => n.RecipientUserId == userId && n.ReadAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.ReadAt, now), cancellationToken);

    public void Add(Notification notification) => db.Notifications.Add(notification);
}

internal sealed class NotificationTypeConfiguration : IEntityTypeConfiguration<NotificationType>
{
    public void Configure(EntityTypeBuilder<NotificationType> builder)
    {
        builder.ToTable("NotificationTypes");
        builder.HasKey(t => t.Id);
        builder.Property(t => t.Id).HasColumnName("Code").HasMaxLength(41);
        builder.Ignore(t => t.Code);
        var comparer = new ValueComparer<LocalizedText>((a, b) => Equals(a, b), v => v.GetHashCode(), v => LocalizedText.FromJson(v.ToJson()));
        var nullableComparer = new ValueComparer<LocalizedText?>((a, b) => Equals(a, b), v => v == null ? 0 : v.GetHashCode(), v => v == null ? null : LocalizedText.FromJson(v.ToJson()));
        builder.Property(t => t.Name).HasConversion(v => v.ToJson(), v => LocalizedText.FromJson(v), comparer).HasColumnType("nvarchar(max)");
        builder.Property(t => t.Description)
            .HasConversion(v => v == null ? null : v.ToJson(), v => v == null ? null : LocalizedText.FromJson(v))
            .HasColumnType("nvarchar(max)")
            .Metadata.SetValueComparer(nullableComparer);
        builder.Property(t => t.Icon).HasMaxLength(40);
        builder.Property(t => t.Tone).HasConversion<string>().HasMaxLength(20);
        builder.Property(t => t.CreatedBy).HasMaxLength(200);
        builder.Property(t => t.UpdatedBy).HasMaxLength(200);
    }
}

internal sealed class NotificationTypeRepository(NotificationsDbContext db) : INotificationTypeRepository
{
    public async Task<NotificationType?> GetAsync(string code, CancellationToken cancellationToken) =>
        db.NotificationTypes.Local.FirstOrDefault(t => t.Id == code) ?? await db.NotificationTypes.FirstOrDefaultAsync(t => t.Id == code, cancellationToken);

    public async Task<IReadOnlyList<NotificationType>> ListAsync(bool activeOnly, CancellationToken cancellationToken) =>
        await db.NotificationTypes.AsNoTracking().Where(t => !activeOnly || t.IsActive).OrderByDescending(t => t.IsSystem).ThenBy(t => t.Id).ToListAsync(cancellationToken);

    public Task<bool> IsInUseAsync(string code, CancellationToken cancellationToken) =>
        db.Notifications.AnyAsync(n => n.Type == code, cancellationToken);

    public void Add(NotificationType type) => db.NotificationTypes.Add(type);

    public void Remove(NotificationType type) => db.NotificationTypes.Remove(type);
}
