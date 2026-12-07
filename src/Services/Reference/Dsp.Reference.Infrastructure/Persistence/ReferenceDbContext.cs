using Dsp.Platform.Application.Messaging;
using Dsp.Platform.Domain.Localization;
using Dsp.Platform.Infrastructure.Persistence;
using Dsp.Reference.Application.Lists;
using Dsp.Reference.Domain.Lists;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.Extensions.DependencyInjection;

namespace Dsp.Reference.Infrastructure.Persistence;

/// <summary>The Reference module's tables (schema "reference"): lists and their items.</summary>
public sealed class ReferenceDbContext(DbContextOptions<ReferenceDbContext> options, IDomainEventDispatcher dispatcher)
    : DspDbContext(options, dispatcher)
{
    public DbSet<ReferenceList> Lists => Set<ReferenceList>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("reference");
        base.OnModelCreating(modelBuilder);
    }
}

internal sealed class ReferenceListConfiguration : IEntityTypeConfiguration<ReferenceList>
{
    private static readonly ValueComparer<LocalizedText> TextComparer = new((a, b) => Equals(a, b), t => t.GetHashCode(), t => t);
    private static readonly ValueComparer<LocalizedText?> NullableTextComparer = new((a, b) => Equals(a, b), t => t == null ? 0 : t.GetHashCode(), t => t);

    public void Configure(EntityTypeBuilder<ReferenceList> builder)
    {
        builder.ToTable("Lists");
        builder.HasKey(l => l.Id);
        builder.Property(l => l.Id).HasColumnName("Code").HasMaxLength(64);
        builder.Property(l => l.Name).HasConversion(t => t.ToJson(), j => LocalizedText.FromJson(j)).HasColumnType("nvarchar(max)").Metadata.SetValueComparer(TextComparer);
        builder.Property(l => l.Description).HasConversion(t => t == null ? null : t.ToJson(), j => j == null ? null : LocalizedText.FromJson(j))
            .HasColumnType("nvarchar(max)").Metadata.SetValueComparer(NullableTextComparer);
        builder.Property(l => l.ParentListCode).HasMaxLength(64);
        builder.Property(l => l.Version).IsConcurrencyToken();
        builder.Property(l => l.UpdatedBy).HasMaxLength(200);
        builder.Ignore(l => l.Items);
        builder.OwnsMany<ReferenceItem>("_items", i =>
        {
            i.ToTable("Items");
            i.WithOwner().HasForeignKey("ListCode");
            i.Property<string>("ListCode").HasMaxLength(64);
            i.HasKey("ListCode", nameof(ReferenceItem.Code));
            i.Property(x => x.Code).HasMaxLength(64);
            i.Property(x => x.Labels).HasConversion(t => t.ToJson(), j => LocalizedText.FromJson(j)).HasColumnType("nvarchar(max)").Metadata.SetValueComparer(TextComparer);
            i.Property(x => x.ParentCode).HasMaxLength(64);
            i.Property(x => x.ExternalCodes).HasJsonConversion();
        });
    }
}

internal sealed class ReferenceListRepository(ReferenceDbContext db) : IReferenceListRepository
{
    public async Task<ReferenceList?> GetAsync(string code, CancellationToken cancellationToken) =>
        db.Lists.Local.FirstOrDefault(l => l.Id == code) ?? await db.Lists.FirstOrDefaultAsync(l => l.Id == code, cancellationToken);

    public async Task<IReadOnlyList<ReferenceList>> ListAsync(CancellationToken cancellationToken) => await db.Lists.AsNoTracking().ToListAsync(cancellationToken);

    public void Add(ReferenceList list) => db.Lists.Add(list);
}

/// <summary>Used only by `dotnet ef` (no running host).</summary>
internal sealed class DesignTimeReferenceDbContextFactory : IDesignTimeDbContextFactory<ReferenceDbContext>
{
    public ReferenceDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<ReferenceDbContext>()
                .UseSqlServer("Server=localhost;Database=dsp-reference;Trusted_Connection=True;TrustServerCertificate=True",
                    sql => sql.MigrationsAssembly(typeof(ReferenceDbContext).Assembly.FullName))
                .Options,
            new DomainEventDispatcher(new ServiceCollection().BuildServiceProvider()));
}
