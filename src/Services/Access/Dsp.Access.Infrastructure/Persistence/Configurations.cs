using Dsp.Access.Domain.Roles;
using Dsp.Platform.Domain.Localization;
using Dsp.Platform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dsp.Access.Infrastructure.Persistence;

internal sealed class RoleConfiguration : IEntityTypeConfiguration<Role>
{
    private static readonly ValueComparer<LocalizedText?> TextComparer =
        new((a, b) => Equals(a, b), t => t == null ? 0 : t.GetHashCode(), t => t);

    public void Configure(EntityTypeBuilder<Role> builder)
    {
        builder.ToTable("Roles");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.Property(r => r.Code).HasMaxLength(50);
        builder.HasIndex(r => r.Code).IsUnique();
        builder.Property(r => r.CreatedBy).HasMaxLength(256);
        builder.Property(r => r.UpdatedBy).HasMaxLength(256);

        // Multi-language texts: JSON objects { "<language>": "<text>" } — new languages need no schema change.
        builder.Property(r => r.Name)
            .HasConversion(t => t.ToJson(), json => LocalizedText.FromJson(json))
            .HasColumnType("nvarchar(max)")
            .Metadata.SetValueComparer(TextComparer);
        builder.Property(r => r.Description)
            .HasConversion(t => t == null ? null : t.ToJson(), json => json == null ? null : LocalizedText.FromJson(json))
            .HasColumnType("nvarchar(max)")
            .Metadata.SetValueComparer(TextComparer);

        builder.Property<List<string>>("_permissions").HasColumnName("Permissions").HasJsonConversion();
        builder.Ignore(r => r.Permissions);
        builder.Ignore(r => r.IsPlatformAdmin);
    }
}

internal sealed class RoleAssignmentConfiguration : IEntityTypeConfiguration<RoleAssignment>
{
    public void Configure(EntityTypeBuilder<RoleAssignment> builder)
    {
        builder.ToTable("RoleAssignments");
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).ValueGeneratedNever();
        builder.Property(a => a.PrincipalType).HasConversion<string>().HasMaxLength(10);
        builder.Property(a => a.PrincipalId).HasMaxLength(256);
        builder.Property(a => a.PrincipalName).HasMaxLength(256);
        builder.Property(a => a.CreatedBy).HasMaxLength(256);
        builder.HasIndex(a => new { a.RoleId, a.PrincipalType, a.PrincipalId }).IsUnique();
        builder.HasIndex(a => new { a.PrincipalType, a.PrincipalId });
        builder.HasOne<Role>().WithMany().HasForeignKey(a => a.RoleId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class StaffMemberConfiguration : IEntityTypeConfiguration<Dsp.Access.Domain.Staff.StaffMember>
{
    private static readonly ValueComparer<LocalizedText> TextComparer =
        new((a, b) => Equals(a, b), t => t.GetHashCode(), t => t);

    public void Configure(EntityTypeBuilder<Dsp.Access.Domain.Staff.StaffMember> builder)
    {
        builder.ToTable("StaffMembers");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Property(s => s.UserId).HasMaxLength(Dsp.Access.Domain.Staff.StaffMember.MaxIdLength);
        builder.HasIndex(s => s.UserId).IsUnique(); // case-insensitive under SQL Server's default collation, like AD
        builder.Property(s => s.Name)
            .HasConversion(t => t.ToJson(), json => LocalizedText.FromJson(json))
            .HasColumnType("nvarchar(max)")
            .Metadata.SetValueComparer(TextComparer);
        builder.Property(s => s.Email).HasMaxLength(256);
        builder.Property(s => s.Source).HasConversion<string>().HasMaxLength(10);
        builder.Property(s => s.CreatedBy).HasMaxLength(256);
        builder.Property<List<string>>("_groups").HasColumnName("Groups").HasJsonConversion();
        builder.Ignore(s => s.Groups);
    }
}
