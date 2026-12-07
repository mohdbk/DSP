using Dsp.Catalog.Domain.Search;
using Dsp.Platform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dsp.Catalog.Infrastructure.Persistence;

internal sealed class SynonymConfiguration : IEntityTypeConfiguration<SearchSynonym>
{
    public void Configure(EntityTypeBuilder<SearchSynonym> builder)
    {
        builder.ToTable("SearchSynonyms");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).HasColumnName("Term").HasMaxLength(60);
        builder.Property(s => s.Alternatives).HasJsonConversion();
        builder.Property(s => s.UpdatedBy).HasMaxLength(200);
    }
}
