using Dsp.Applications.Domain.Applications;
using Dsp.Platform.Domain.Localization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dsp.Applications.Infrastructure.Persistence;

internal sealed class DraftConfiguration : IEntityTypeConfiguration<ApplicationDraft>
{
    public void Configure(EntityTypeBuilder<ApplicationDraft> builder)
    {
        builder.ToTable("ApplicationDrafts", t => t.HasCheckConstraint("CK_ApplicationDrafts_Data_IsJson", "ISJSON([Data]) = 1"));
        builder.HasKey(d => d.Id);
        builder.Property(d => d.Id).ValueGeneratedNever();
        builder.Property(d => d.UserId).HasMaxLength(200);
        builder.HasIndex(d => new { d.UserId, d.ServiceId }).IsUnique();
        builder.Property(d => d.ServiceName).HasConversion(v => v.ToJson(), v => LocalizedText.FromJson(v)).HasColumnType("nvarchar(max)");
        builder.Property(d => d.Data).HasColumnType("nvarchar(max)");
    }
}
