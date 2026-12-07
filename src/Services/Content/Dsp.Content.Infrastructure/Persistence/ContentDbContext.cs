using System.Text.Json;
using Dsp.Content.Application.Abstractions;
using Dsp.Content.Domain.Media;
using Dsp.Content.Domain.Slides;
using Dsp.Platform.Application.Messaging;
using Dsp.Platform.Domain.Localization;
using Dsp.Platform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.Extensions.DependencyInjection;

namespace Dsp.Content.Infrastructure.Persistence;

public sealed class ContentDbContext(DbContextOptions<ContentDbContext> options, IDomainEventDispatcher dispatcher)
    : DspDbContext(options, dispatcher)
{
    public DbSet<MediaAsset> Media => Set<MediaAsset>();
    public DbSet<HeroSlide> HeroSlides => Set<HeroSlide>();
    public DbSet<Dsp.Content.Domain.Feedback.PageFeedback> Feedback => Set<Dsp.Content.Domain.Feedback.PageFeedback>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("content");
        base.OnModelCreating(modelBuilder);
    }
}

internal static class Converters
{
    public static readonly ValueComparer<LocalizedText> LocalizedComparer =
        new((a, b) => Equals(a, b), v => v.GetHashCode(), v => LocalizedText.FromJson(v.ToJson()));

    public static PropertyBuilder<LocalizedText> HasLocalizedJson(this PropertyBuilder<LocalizedText> p) =>
        p.HasConversion(v => v.ToJson(), v => LocalizedText.FromJson(v), LocalizedComparer).HasColumnType("nvarchar(max)");
}

internal sealed class MediaAssetConfiguration : IEntityTypeConfiguration<MediaAsset>
{
    public void Configure(EntityTypeBuilder<MediaAsset> builder)
    {
        builder.ToTable("Media");
        builder.HasKey(m => m.Id);
        builder.Property(m => m.Id).ValueGeneratedNever();
        builder.Property(m => m.Kind).HasConversion<string>().HasMaxLength(10);
        builder.Property(m => m.FileName).HasMaxLength(255);
        builder.Property(m => m.ContentType).HasMaxLength(100);
        builder.Property(m => m.StorageKey).HasMaxLength(300);
        builder.Property(m => m.Sha256).HasMaxLength(64).IsFixedLength();
        builder.Property(m => m.UploadedBy).HasMaxLength(200);
    }
}

internal sealed class HeroSlideConfiguration : IEntityTypeConfiguration<HeroSlide>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public void Configure(EntityTypeBuilder<HeroSlide> builder)
    {
        builder.ToTable("HeroSlides", t => t.HasCheckConstraint("CK_HeroSlides_Schedule", "[EndsAt] IS NULL OR [StartsAt] IS NULL OR [EndsAt] > [StartsAt]"));
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Property(s => s.Kind).HasConversion<string>().HasMaxLength(10);
        builder.Property(s => s.UpdatedBy).HasMaxLength(200);
        builder.Property(s => s.Title).HasLocalizedJson();
        builder.Property(s => s.Subtitle).HasLocalizedJson();
        builder.Property(s => s.AltText).HasColumnName("Alt").HasLocalizedJson();
        builder.HasIndex(s => s.SortOrder);

        builder.Property<List<Guid>>("_videoMediaIds").HasColumnName("VideoMediaIds")
            .HasConversion(v => JsonSerializer.Serialize(v, Json), v => JsonSerializer.Deserialize<List<Guid>>(v, Json) ?? new List<Guid>(),
                new ValueComparer<List<Guid>>((a, b) => a!.SequenceEqual(b!), v => v.Aggregate(0, HashCode.Combine), v => v.ToList()))
            .HasColumnType("nvarchar(max)");
        builder.Ignore(s => s.VideoMediaIds);
        builder.Ignore(s => s.ReferencedMediaIds);

        builder.OwnsOne(s => s.Cta, cta =>
        {
            cta.Property(c => c.Label).HasColumnName("CtaLabel").HasLocalizedJson();
            cta.Property(c => c.Href).HasColumnName("CtaHref").HasMaxLength(500);
        });
    }
}

internal sealed class MediaRepository(ContentDbContext db) : IMediaRepository
{
    public async Task<MediaAsset?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        db.Media.Local.FirstOrDefault(m => m.Id == id) ?? await db.Media.FirstOrDefaultAsync(m => m.Id == id, cancellationToken);

    public async Task<IReadOnlyList<MediaAsset>> ListAsync(MediaKind? kind, CancellationToken cancellationToken) =>
        await db.Media.AsNoTracking().Where(m => kind == null || m.Kind == kind).ToListAsync(cancellationToken);

    public async Task<IReadOnlyDictionary<Guid, MediaAsset>> GetManyAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken)
    {
        var list = ids.Distinct().ToList();
        return list.Count == 0
            ? new Dictionary<Guid, MediaAsset>()
            : await db.Media.AsNoTracking().Where(m => list.Contains(m.Id)).ToDictionaryAsync(m => m.Id, cancellationToken);
    }

    public void Add(MediaAsset media) => db.Media.Add(media);

    public void Remove(MediaAsset media) => db.Media.Remove(media);
}

internal sealed class HeroSlideRepository(ContentDbContext db) : IHeroSlideRepository
{
    public async Task<HeroSlide?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        db.HeroSlides.Local.FirstOrDefault(s => s.Id == id) ?? await db.HeroSlides.FirstOrDefaultAsync(s => s.Id == id, cancellationToken);

    public async Task<IReadOnlyList<HeroSlide>> ListAsync(CancellationToken cancellationToken) =>
        await db.HeroSlides.ToListAsync(cancellationToken);

    public async Task<bool> AnyReferencesAsync(Guid mediaId, CancellationToken cancellationToken)
    {
        // Few slides: check in memory (video ids are a JSON column).
        var slides = await db.HeroSlides.AsNoTracking().ToListAsync(cancellationToken);
        return slides.Any(s => s.ReferencedMediaIds.Contains(mediaId));
    }

    public void Add(HeroSlide slide) => db.HeroSlides.Add(slide);

    public void Remove(HeroSlide slide) => db.HeroSlides.Remove(slide);
}

/// <summary>Used only by `dotnet ef` (migrations).</summary>
internal sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<ContentDbContext>
{
    public ContentDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<ContentDbContext>()
                .UseSqlServer("Server=localhost;Database=dsp-content;Trusted_Connection=True;TrustServerCertificate=True").Options,
            new DomainEventDispatcher(new ServiceCollection().BuildServiceProvider()));
}

internal sealed class PageFeedbackConfiguration : IEntityTypeConfiguration<Dsp.Content.Domain.Feedback.PageFeedback>
{
    public void Configure(EntityTypeBuilder<Dsp.Content.Domain.Feedback.PageFeedback> builder)
    {
        builder.ToTable("PageFeedback");
        builder.HasKey(f => f.Id);
        builder.Property(f => f.Id).ValueGeneratedNever();
        builder.Property(f => f.PagePath).HasMaxLength(300);
        builder.HasIndex(f => new { f.PagePath, f.CreatedAt });
        builder.Property(f => f.Reason).HasConversion<string>().HasMaxLength(30);
        builder.Property(f => f.Comment).HasMaxLength(1000);
        builder.Property(f => f.Language).HasMaxLength(10);
        builder.Property(f => f.UserId).HasMaxLength(200);
    }
}

internal sealed class FeedbackRepository(ContentDbContext db) : Dsp.Content.Application.Feedback.IFeedbackRepository
{
    public IQueryable<Dsp.Content.Domain.Feedback.PageFeedback> Query() => db.Feedback.AsNoTracking();

    public void Add(Dsp.Content.Domain.Feedback.PageFeedback feedback) => db.Feedback.Add(feedback);
}
