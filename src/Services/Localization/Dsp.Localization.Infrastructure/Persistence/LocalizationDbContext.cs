using Dsp.Localization.Domain.Languages;
using Dsp.Localization.Domain.Translations;
using Dsp.Platform.Application.Messaging;
using Dsp.Platform.Domain.Localization;
using Dsp.Platform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Language = Dsp.Localization.Domain.Languages.Language;

namespace Dsp.Localization.Infrastructure.Persistence;

public sealed class LocalizationDbContext(DbContextOptions<LocalizationDbContext> options, IDomainEventDispatcher dispatcher)
    : DspDbContext(options, dispatcher)
{
    public DbSet<Language> Languages => Set<Language>();
    public DbSet<TranslationEntry> Translations => Set<TranslationEntry>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("localization");
        base.OnModelCreating(modelBuilder);
    }
}

internal sealed class LanguageConfiguration : IEntityTypeConfiguration<Language>
{
    public void Configure(EntityTypeBuilder<Language> builder)
    {
        builder.ToTable("Languages");
        builder.HasKey(l => l.Id);
        builder.Property(l => l.Id).HasColumnName("Code").HasMaxLength(12).ValueGeneratedNever();
        builder.Ignore(l => l.Code);
        builder.Property(l => l.NativeName).HasMaxLength(100);
        builder.Property(l => l.EnglishName).HasMaxLength(100);
        builder.Property(l => l.Direction).HasConversion<string>().HasMaxLength(3);
    }
}

internal sealed class TranslationEntryConfiguration : IEntityTypeConfiguration<TranslationEntry>
{
    private static readonly ValueComparer<LocalizedText> Comparer =
        new((a, b) => Equals(a, b), v => v.GetHashCode(), v => LocalizedText.FromJson(v.ToJson()));

    public void Configure(EntityTypeBuilder<TranslationEntry> builder)
    {
        builder.ToTable("Translations", t => t.HasCheckConstraint("CK_Translations_ValuesIsJson", "ISJSON([Values]) = 1"));
        builder.HasKey(t => t.Id);
        builder.Property(t => t.Id).ValueGeneratedOnAdd();
        builder.Property(t => t.Namespace).HasMaxLength(41);
        builder.Property(t => t.Key).HasMaxLength(200);
        builder.HasIndex(t => new { t.Namespace, t.Key }).IsUnique();
        builder.Property(t => t.Values).HasConversion(v => v.ToJson(), v => LocalizedText.FromJson(v), Comparer).HasColumnType("nvarchar(max)");
        builder.Property(t => t.UpdatedBy).HasMaxLength(200);
    }
}
