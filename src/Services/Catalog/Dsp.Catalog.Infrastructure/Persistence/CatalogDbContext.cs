using Dsp.Catalog.Domain.Services;
using Dsp.Catalog.Domain.Topics;
using Dsp.Catalog.Domain.Workflows;
using Dsp.Platform.Application.Messaging;
using Dsp.Platform.Domain.Localization;
using Dsp.Platform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dsp.Catalog.Infrastructure.Persistence;

public sealed class CatalogDbContext(DbContextOptions<CatalogDbContext> options, IDomainEventDispatcher dispatcher)
    : DspDbContext(options, dispatcher)
{
    public DbSet<CatalogService> Services => Set<CatalogService>();
    public DbSet<Topic> Topics => Set<Topic>();
    public DbSet<Dsp.Catalog.Domain.Search.SearchSynonym> Synonyms => Set<Dsp.Catalog.Domain.Search.SearchSynonym>();

    /// <summary>Published Service Studio processes, from the Workflow service's events.</summary>
    public DbSet<KnownProcess> KnownProcesses => Set<KnownProcess>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("catalog");
        base.OnModelCreating(modelBuilder);
    }
}

internal sealed class CatalogServiceConfiguration : IEntityTypeConfiguration<CatalogService>
{
    private static readonly ValueComparer<ServiceDocument> DocumentComparer =
        new((a, b) => a!.Json == b!.Json, d => d.Json.GetHashCode(StringComparison.Ordinal), d => d);

    public void Configure(EntityTypeBuilder<CatalogService> builder)
    {
        builder.ToTable("Services");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Property(s => s.Code).HasMaxLength(50);
        builder.HasIndex(s => s.Code).IsUnique();
        builder.Property(s => s.Slug).HasMaxLength(100);
        builder.HasIndex(s => s.Slug).IsUnique();
        builder.Property(s => s.UpdatedBy).HasMaxLength(200);

        // Current-value projection columns.
        builder.Property(s => s.Name).HasLocalizedJson();
        builder.Property(s => s.Summary).HasLocalizedJson();
        builder.Property(s => s.Topic).HasMaxLength(100);
        builder.HasIndex(s => new { s.Topic, s.IsActive });
        builder.Property(s => s.Audiences).HasMaxLength(200);
        builder.Property(s => s.FeeType).HasConversion<string>().HasMaxLength(10);
        builder.Property(s => s.Currency).HasMaxLength(3).IsFixedLength();
        builder.Property(s => s.Icon).HasMaxLength(100);
        builder.Property(s => s.ApplicationMode).HasConversion<string>().HasMaxLength(10);
        builder.Property(s => s.SearchText).HasColumnType("nvarchar(max)");

        builder.Ignore(s => s.Versions);
        builder.Ignore(s => s.Draft);
        builder.Ignore(s => s.Published);
        builder.Ignore(s => s.IsPubliclyVisible);

        // Immutable document history.
        builder.OwnsMany<ServiceVersion>("_versions", v =>
        {
            v.ToTable("ServiceVersions", t => t.HasCheckConstraint("CK_ServiceVersions_DocumentIsJson", "ISJSON([Document]) = 1"));
            v.WithOwner().HasForeignKey(x => x.ServiceId);
            v.HasKey(x => new { x.ServiceId, x.Version });
            v.Property(x => x.Version).ValueGeneratedNever();
            v.Property(x => x.State).HasConversion<string>().HasMaxLength(10);
            v.Property(x => x.CreatedBy).HasMaxLength(200);
            v.Property(x => x.PublishedBy).HasMaxLength(200);
            v.Property(x => x.Document)
                .HasConversion(d => d.Json, json => ServiceDocument.Load(json), DocumentComparer)
                .HasColumnType("nvarchar(max)");
        });
    }
}

internal sealed class TopicConfiguration : IEntityTypeConfiguration<Topic>
{
    public void Configure(EntityTypeBuilder<Topic> builder)
    {
        builder.ToTable("Topics");
        builder.HasKey(t => t.Id);
        builder.Property(t => t.Id).HasColumnName("Slug").HasMaxLength(100);
        builder.Ignore(t => t.Slug);
        builder.Property(t => t.Icon).HasMaxLength(100);
        builder.Property(t => t.Name).HasLocalizedJson();
    }
}

internal static class LocalizedTextMapping
{
    private static readonly ValueComparer<LocalizedText> Comparer =
        new((a, b) => Equals(a, b), v => v.GetHashCode(), v => LocalizedText.FromJson(v.ToJson()));

    /// <summary>Stores a <see cref="LocalizedText"/> as a JSON object ({"ar": "…", "en": "…"}) — any number of languages.</summary>
    public static PropertyBuilder<LocalizedText> HasLocalizedJson(this PropertyBuilder<LocalizedText> property) =>
        property.HasConversion(v => v.ToJson(), v => LocalizedText.FromJson(v), Comparer).HasColumnType("nvarchar(max)");
}
