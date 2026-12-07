using Dsp.Platform.Application.Messaging;
using Dsp.Platform.Domain.Localization;
using Dsp.Platform.Infrastructure.Persistence;
using Dsp.Registry.Application.Abstractions;
using Dsp.Registry.Domain.Items;
using Dsp.Registry.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.Extensions.DependencyInjection;
using System.Text.Json;

namespace Dsp.Registry.Infrastructure.Persistence;

/// <summary>The Registry module's tables (schema "registry"): organisations, representatives, item types and items.</summary>
public sealed class RegistryDbContext(DbContextOptions<RegistryDbContext> options, IDomainEventDispatcher dispatcher)
    : DspDbContext(options, dispatcher)
{
    public const string Schema = "registry";

    public DbSet<RegistryEntity> Entities => Set<RegistryEntity>();
    public DbSet<EntityType> EntityTypes => Set<EntityType>();
    public DbSet<Dsp.Registry.Domain.Connectors.LookupConnector> LookupConnectors => Set<Dsp.Registry.Domain.Connectors.LookupConnector>();
    public DbSet<RegistryItemType> ItemTypes => Set<RegistryItemType>();
    public DbSet<RegistryItem> Items => Set<RegistryItem>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        base.OnModelCreating(modelBuilder);
    }
}

internal static class Columns
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private static readonly ValueComparer<LocalizedText> TextComparer =
        new((a, b) => Equals(a, b), v => v.GetHashCode(), v => LocalizedText.FromJson(v.ToJson()));

    private static readonly ValueComparer<LocalizedText?> NullableTextComparer =
        new((a, b) => Equals(a, b), v => v == null ? 0 : v.GetHashCode(), v => v == null ? null : LocalizedText.FromJson(v.ToJson()));

    private static readonly ValueComparer<List<string>> ListComparer =
        new((a, b) => a!.SequenceEqual(b!), v => v.Aggregate(0, (h, s) => HashCode.Combine(h, s)), v => v.ToList());

    public static PropertyBuilder<LocalizedText> AsJson(this PropertyBuilder<LocalizedText> p) =>
        p.HasConversion(v => v.ToJson(), v => LocalizedText.FromJson(v), TextComparer).HasColumnType("nvarchar(max)");

    public static PropertyBuilder<LocalizedText?> AsNullableJson(this PropertyBuilder<LocalizedText?> p) =>
        p.HasConversion(v => v == null ? null : v.ToJson(), v => v == null ? null : LocalizedText.FromJson(v), NullableTextComparer).HasColumnType("nvarchar(max)");

    public static PropertyBuilder<List<int>> AsJson(this PropertyBuilder<List<int>> p) =>
        p.HasConversion(v => JsonSerializer.Serialize(v, Json), v => JsonSerializer.Deserialize<List<int>>(v, Json) ?? new List<int>(),
                new ValueComparer<List<int>>((a, b) => a!.SequenceEqual(b!), v => v.Aggregate(0, HashCode.Combine), v => v.ToList()))
            .HasColumnType("nvarchar(max)");

    public static PropertyBuilder<List<string>> AsJson(this PropertyBuilder<List<string>> p) =>
        p.HasConversion(v => JsonSerializer.Serialize(v, Json), v => JsonSerializer.Deserialize<List<string>>(v, Json) ?? new List<string>(), ListComparer)
            .HasColumnType("nvarchar(max)");
}

internal sealed class EntityTypeConfiguration : IEntityTypeConfiguration<EntityType>
{
    public void Configure(EntityTypeBuilder<EntityType> builder)
    {
        builder.ToTable("EntityTypes");
        builder.HasKey(t => t.Id);
        builder.Property(t => t.Id).HasColumnName("Code").HasMaxLength(64);
        builder.Property(t => t.Name).AsJson();
        builder.Property(t => t.Description).AsNullableJson();
        builder.Property(t => t.Identifiers).HasJsonConversion();
        builder.Property(t => t.Roles).HasJsonConversion();
        builder.Property(t => t.ProfileSchema).HasColumnType("nvarchar(max)");
        builder.Property(t => t.ProfileUiSchema).HasColumnType("nvarchar(max)");
        builder.Property(t => t.UpdatedBy).HasMaxLength(200);
        builder.Property(t => t.RegistrationServiceCode).HasMaxLength(50);
        builder.Property(t => t.LookupConnectorCode).HasMaxLength(64);
    }
}

internal sealed class LookupConnectorConfiguration : IEntityTypeConfiguration<Dsp.Registry.Domain.Connectors.LookupConnector>
{
    public void Configure(EntityTypeBuilder<Dsp.Registry.Domain.Connectors.LookupConnector> builder)
    {
        builder.ToTable("LookupConnectors");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).HasColumnName("Code").HasMaxLength(64);
        builder.Property(c => c.Name).AsJson();
        builder.Property(c => c.UrlTemplate).HasMaxLength(1000);
        builder.Property(c => c.Headers).HasJsonConversion();
        builder.Property(c => c.NamePaths).HasJsonConversion();
        builder.Property(c => c.ProfileMapping).HasJsonConversion();
        builder.Property(c => c.UpdatedBy).HasMaxLength(200);
    }
}

internal sealed class LookupConnectorRepository(RegistryDbContext db) : ILookupConnectorRepository
{
    public async Task<Dsp.Registry.Domain.Connectors.LookupConnector?> GetAsync(string code, CancellationToken cancellationToken) =>
        db.LookupConnectors.Local.FirstOrDefault(c => c.Id == code) ?? await db.LookupConnectors.FirstOrDefaultAsync(c => c.Id == code, cancellationToken);

    public async Task<IReadOnlyList<Dsp.Registry.Domain.Connectors.LookupConnector>> ListAsync(CancellationToken cancellationToken) =>
        await db.LookupConnectors.AsNoTracking().ToListAsync(cancellationToken);

    public void Add(Dsp.Registry.Domain.Connectors.LookupConnector connector) => db.LookupConnectors.Add(connector);
}

internal sealed class RegistryEntityConfiguration : IEntityTypeConfiguration<RegistryEntity>
{
    public void Configure(EntityTypeBuilder<RegistryEntity> builder)
    {
        builder.ToTable("Entities", t => t.HasCheckConstraint("CK_Entities_ProfileIsJson", "ISJSON([Profile]) = 1"));
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();
        builder.Property(e => e.TypeCode).HasMaxLength(64);
        builder.HasIndex(e => e.TypeCode);
        builder.Property(e => e.Identifiers).HasJsonConversion();
        builder.Property(e => e.IdentityKey).HasMaxLength(600);
        builder.HasIndex(e => e.IdentityKey).IsUnique();
        builder.Property(e => e.Name).AsJson();
        builder.Property(e => e.Profile).HasColumnType("nvarchar(max)");
        builder.Property(e => e.VerificationReference).HasMaxLength(100);
        builder.HasIndex(e => e.VerificationReference);
        builder.Property(e => e.Status).HasConversion<string>().HasMaxLength(30);
        builder.Property(e => e.UpdatedBy).HasMaxLength(200);
        builder.Property(e => e.Version).IsConcurrencyToken();

        builder.Ignore(e => e.Representatives);
        builder.Ignore(e => e.Snapshots);

        builder.OwnsMany<Representative>("_representatives", r =>
        {
            r.ToTable("EntityRepresentatives");
            r.WithOwner().HasForeignKey("EntityId");
            r.HasKey(x => x.Id);
            r.Property(x => x.Id).ValueGeneratedNever();
            r.Property(x => x.UserId).HasMaxLength(200);
            r.HasIndex(x => x.UserId);
            r.Property(x => x.EmiratesId).HasMaxLength(15).IsUnicode(false);
            r.HasIndex(x => x.EmiratesId);
            r.Property(x => x.Name).AsJson();
            r.Property(x => x.RoleCode).HasMaxLength(64);
            r.Property(x => x.AllowedCategories).AsJson();
            r.Property(x => x.AddedBy).HasMaxLength(200);
        });

        builder.OwnsMany<EntitySnapshot>("_snapshots", v =>
        {
            v.ToTable("EntityVersions");
            v.WithOwner().HasForeignKey(x => x.EntityId);
            v.HasKey(x => new { x.EntityId, x.Version });
            v.Property(x => x.Version).ValueGeneratedNever();
            v.Property(x => x.Name).AsJson();
            v.Property(x => x.Identifiers).HasJsonConversion();
            v.Property(x => x.Profile).HasColumnType("nvarchar(max)");
            v.Property(x => x.VerificationReference).HasMaxLength(100);
            v.Property(x => x.Status).HasConversion<string>().HasMaxLength(30);
            v.Property(x => x.CreatedBy).HasMaxLength(200);
        });
    }
}

internal sealed class RegistryItemTypeConfiguration : IEntityTypeConfiguration<RegistryItemType>
{
    public void Configure(EntityTypeBuilder<RegistryItemType> builder)
    {
        builder.ToTable("ItemTypes");
        builder.HasKey(t => t.Id);
        builder.Property(t => t.Id).HasColumnName("Code").HasMaxLength(64);
        builder.Property(t => t.Name).AsJson();
        builder.Property(t => t.Description).AsNullableJson();
        builder.Property(t => t.NumberPrefix).HasMaxLength(10);
        builder.Property(t => t.Holders).HasConversion<string>().HasMaxLength(40);
        builder.Property(t => t.UpdatedBy).HasMaxLength(200);
        builder.Property(t => t.ParentTypeCode).HasMaxLength(64);
        builder.Property(t => t.ReminderDays).AsJson();
        builder.Property(t => t.HolderEntityTypes).AsJson();
        builder.Property(t => t.ReminderTitle).AsNullableJson();
        builder.Property(t => t.ReminderBody).AsNullableJson();
        builder.Property(t => t.LastSequence).IsConcurrencyToken(); // two concurrent issues never get the same number
    }
}

internal sealed class RegistryItemConfiguration : IEntityTypeConfiguration<RegistryItem>
{
    public void Configure(EntityTypeBuilder<RegistryItem> builder)
    {
        builder.ToTable("Items", t => t.HasCheckConstraint("CK_Items_DataIsJson", "ISJSON([Data]) = 1"));
        builder.HasKey(i => i.Id);
        builder.Property(i => i.Id).ValueGeneratedNever();
        builder.Property(i => i.TypeCode).HasMaxLength(64);
        builder.Property(i => i.Number).HasMaxLength(40);
        builder.HasIndex(i => i.Number).IsUnique();
        builder.Property(i => i.VerificationCode).HasMaxLength(12).IsUnicode(false);
        builder.HasIndex(i => i.VerificationCode).IsUnique().HasFilter("[VerificationCode] IS NOT NULL");
        builder.Property(i => i.Status).HasConversion<string>().HasMaxLength(20);
        builder.HasIndex(i => new { i.Status, i.ExpiresAt });
        builder.HasIndex(i => i.SourceApplicationId);
        builder.HasIndex(i => i.ParentItemId);
        builder.Property(i => i.Data).HasColumnType("nvarchar(max)");
        builder.Property(i => i.RemindersSent).HasConversion(
                v => string.Join(',', v), v => v.Length == 0 ? new List<int>() : v.Split(',', StringSplitOptions.None).Select(int.Parse).ToList(),
                new ValueComparer<List<int>>((a, b) => a!.SequenceEqual(b!), v => v.Aggregate(0, HashCode.Combine), v => v.ToList()))
            .HasMaxLength(100);

        builder.OwnsOne(i => i.Holder, h =>
        {
            h.Property(x => x.Kind).HasColumnName("HolderKind").HasConversion<string>().HasMaxLength(20);
            h.Property(x => x.Id).HasColumnName("HolderId").HasMaxLength(200).IsRequired();
            h.Property(x => x.Name).HasColumnName("HolderName").AsJson().IsRequired();
            h.Property(x => x.EntityVersion).HasColumnName("HolderEntityVersion");
            h.Property(x => x.EntityTypeCode).HasColumnName("HolderEntityType").HasMaxLength(64);
            h.HasIndex(x => new { x.Kind, x.Id });
        });
        builder.Navigation(i => i.Holder).IsRequired();

        builder.Ignore(i => i.History);
        builder.OwnsMany<RegistryItemEvent>("_history", e =>
        {
            e.ToTable("ItemHistory");
            e.WithOwner().HasForeignKey(x => x.ItemId);
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Action).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Data).HasColumnType("nvarchar(max)");
            e.Property(x => x.By).HasMaxLength(200);
            e.Property(x => x.Note).HasMaxLength(2000);
        });
    }
}

internal sealed class EntityRepository(RegistryDbContext db) : IEntityRepository
{
    public async Task<RegistryEntity?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        db.Entities.Local.FirstOrDefault(e => e.Id == id) ?? await db.Entities.FirstOrDefaultAsync(e => e.Id == id, cancellationToken);

    public async Task<IReadOnlyList<RegistryEntity>> ListForPersonAsync(Person person, CancellationToken cancellationToken)
    {
        var (userId, emiratesId) = (person.UserId, person.EmiratesId);
        return await db.Entities
            .Where(e => EF.Property<List<Representative>>(e, "_representatives").Any(r => (userId != null && r.UserId == userId) || (emiratesId != null && r.EmiratesId == emiratesId)))
            .ToListAsync(cancellationToken);
    }

    public IQueryable<RegistryEntity> Query() => db.Entities.AsNoTracking();

    public IQueryable<RegistryEntity> Search(IQueryable<RegistryEntity> query, string text)
    {
        var term = $"%{text.Trim()}%";
        return query.Where(e => EF.Functions.Like(e.IdentityKey, term) || (e.VerificationReference != null && EF.Functions.Like(e.VerificationReference, term))
            || EF.Functions.Like(EF.Property<string>(e, nameof(RegistryEntity.Name)), term));
    }

    public async Task<(IReadOnlyList<RegistryEntity> Items, int Total)> SearchAsync(string? query, string? typeCode, EntityStatus? status, int page, int pageSize, CancellationToken cancellationToken)
    {
        var q = db.Entities.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(typeCode))
        {
            q = q.Where(e => e.TypeCode == typeCode);
        }

        if (status is { } s)
        {
            q = q.Where(e => e.Status == s);
        }

        if (!string.IsNullOrWhiteSpace(query))
        {
            var term = $"%{query.Trim()}%";
            q = q.Where(e => EF.Functions.Like(e.IdentityKey, term) || (e.VerificationReference != null && EF.Functions.Like(e.VerificationReference, term))
                || EF.Functions.Like(EF.Property<string>(e, nameof(RegistryEntity.Name)), term));
        }

        var total = await q.CountAsync(cancellationToken);
        var items = await q.OrderByDescending(e => e.UpdatedAt).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        return (items, total);
    }

    public Task<bool> ExistsAsync(string identityKey, CancellationToken cancellationToken) =>
        db.Entities.AnyAsync(e => e.IdentityKey == identityKey, cancellationToken);

    public Task<int> CountOfTypeAsync(string typeCode, CancellationToken cancellationToken) =>
        db.Entities.CountAsync(e => e.TypeCode == typeCode, cancellationToken);

    public async Task<RegistryEntity?> FindByVerificationReferenceAsync(string reference, CancellationToken cancellationToken) =>
        db.Entities.Local.FirstOrDefault(e => e.VerificationReference == reference)
        ?? await db.Entities.FirstOrDefaultAsync(e => e.VerificationReference == reference, cancellationToken);

    public void Add(RegistryEntity entity) => db.Entities.Add(entity);
}

internal sealed class EntityTypeRepository(RegistryDbContext db) : IEntityTypeRepository
{
    public async Task<EntityType?> GetAsync(string code, CancellationToken cancellationToken) =>
        db.EntityTypes.Local.FirstOrDefault(t => t.Id == code) ?? await db.EntityTypes.FirstOrDefaultAsync(t => t.Id == code, cancellationToken);

    public async Task<IReadOnlyList<EntityType>> ListAsync(CancellationToken cancellationToken) => await db.EntityTypes.AsNoTracking().ToListAsync(cancellationToken);

    public void Add(EntityType type) => db.EntityTypes.Add(type);
}

internal sealed class RegistryItemRepository(RegistryDbContext db) : IRegistryItemRepository
{
    public async Task<RegistryItem?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        db.Items.Local.FirstOrDefault(i => i.Id == id) ?? await db.Items.FirstOrDefaultAsync(i => i.Id == id, cancellationToken);

    public async Task<RegistryItem?> FindByVerificationCodeAsync(string code, CancellationToken cancellationToken) =>
        await db.Items.AsNoTracking().FirstOrDefaultAsync(i => i.VerificationCode == code, cancellationToken);

    public async Task<IReadOnlyList<RegistryItem>> ListWithoutVerificationCodeAsync(int take, CancellationToken cancellationToken) =>
        await db.Items.Where(i => i.VerificationCode == null).OrderBy(i => i.IssuedAt).Take(take).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<RegistryItem>> ListForHoldersAsync(string userId, IReadOnlyCollection<Guid> entityIds, CancellationToken cancellationToken)
    {
        var orgIds = entityIds.Select(id => id.ToString()).ToList();
        return await db.Items.AsNoTracking()
            .Where(i => (i.Holder.Kind == HolderKind.Person && i.Holder.Id == userId) || (i.Holder.Kind == HolderKind.Entity && orgIds.Contains(i.Holder.Id)))
            .ToListAsync(cancellationToken);
    }

    public IQueryable<RegistryItem> Query() => db.Items.AsNoTracking();

    public IQueryable<RegistryItem> Search(IQueryable<RegistryItem> query, string text)
    {
        var term = text.Trim();
        return query.Where(i => i.Number.Contains(term) || i.Holder.Id == term);
    }

    public async Task<(IReadOnlyList<RegistryItem> Items, int Total)> SearchAsync(string? typeCode, RegistryItemStatus? status, string? query, int page, int pageSize, CancellationToken cancellationToken)
    {
        var q = db.Items.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(typeCode))
        {
            q = q.Where(i => i.TypeCode == typeCode);
        }

        if (status is { } s)
        {
            q = q.Where(i => i.Status == s);
        }

        if (!string.IsNullOrWhiteSpace(query))
        {
            var term = query.Trim();
            q = q.Where(i => i.Number.Contains(term) || i.Holder.Id == term);
        }

        var total = await q.CountAsync(cancellationToken);
        var items = await q.OrderByDescending(i => i.IssuedAt).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        return (items, total);
    }

    public async Task<RegistryItem?> FindIssuedForApplicationAsync(Guid applicationId, string typeCode, CancellationToken cancellationToken) =>
        db.Items.Local.FirstOrDefault(i => i.SourceApplicationId == applicationId && i.TypeCode == typeCode)
        ?? await db.Items.FirstOrDefaultAsync(i => i.SourceApplicationId == applicationId && i.TypeCode == typeCode, cancellationToken);

    public async Task<IReadOnlyList<RegistryItem>> ListChildrenAsync(Guid parentItemId, CancellationToken cancellationToken) =>
        await db.Items.AsNoTracking().Where(i => i.ParentItemId == parentItemId).OrderBy(i => i.Number).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<RegistryItem>> ListExpiringAsync(DateTimeOffset now, int withinDays, int take, CancellationToken cancellationToken)
    {
        var horizon = now.AddDays(withinDays);
        return await db.Items.Where(i => i.Status == RegistryItemStatus.Active && i.ExpiresAt != null && i.ExpiresAt > now && i.ExpiresAt <= horizon)
            .OrderBy(i => i.ExpiresAt).Take(take).ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<RegistryItem>> ListDueForExpiryAsync(DateTimeOffset now, int take, CancellationToken cancellationToken) =>
        await db.Items.Where(i => i.Status == RegistryItemStatus.Active && i.ExpiresAt != null && i.ExpiresAt <= now).Take(take).ToListAsync(cancellationToken);

    public void Add(RegistryItem item) => db.Items.Add(item);
}

internal sealed class RegistryItemTypeRepository(RegistryDbContext db) : IRegistryItemTypeRepository
{
    public async Task<RegistryItemType?> GetAsync(string code, CancellationToken cancellationToken) =>
        db.ItemTypes.Local.FirstOrDefault(t => t.Id == code) ?? await db.ItemTypes.FirstOrDefaultAsync(t => t.Id == code, cancellationToken);

    public async Task<IReadOnlyList<RegistryItemType>> ListAsync(CancellationToken cancellationToken) => await db.ItemTypes.AsNoTracking().ToListAsync(cancellationToken);

    public void Add(RegistryItemType type) => db.ItemTypes.Add(type);
}

/// <summary>Used only by `dotnet ef` (no running host).</summary>
internal sealed class DesignTimeRegistryDbContextFactory : IDesignTimeDbContextFactory<RegistryDbContext>
{
    public RegistryDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<RegistryDbContext>()
            .UseSqlServer("Server=localhost;Database=dsp-registry;Trusted_Connection=True;TrustServerCertificate=True",
                sql => sql.MigrationsAssembly(typeof(RegistryDbContext).Assembly.FullName))
            .Options;
        return new RegistryDbContext(options, new DomainEventDispatcher(new ServiceCollection().BuildServiceProvider()));
    }
}
