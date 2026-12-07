using Dsp.Documents.Application.Certificates;
using Dsp.Documents.Domain.Certificates;
using Dsp.Platform.Domain.Localization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dsp.Documents.Infrastructure.Persistence;

internal sealed class CertificateTemplateConfiguration : IEntityTypeConfiguration<CertificateTemplate>
{
    public void Configure(EntityTypeBuilder<CertificateTemplate> builder)
    {
        builder.ToTable("CertificateTemplates");
        builder.HasKey(t => t.Id);
        builder.Property(t => t.Id).HasColumnName("Code").HasMaxLength(64);
        builder.Property(t => t.Name).HasConversion(v => v.ToJson(), v => LocalizedText.FromJson(v)).HasColumnType("nvarchar(max)");
        builder.Property(t => t.Html).HasColumnType("nvarchar(max)");
        builder.Property(t => t.Orientation).HasConversion<string>().HasMaxLength(20);
        builder.Property(t => t.UpdatedBy).HasMaxLength(200);
    }
}

internal sealed class CertificateConfiguration : IEntityTypeConfiguration<Certificate>
{
    public void Configure(EntityTypeBuilder<Certificate> builder)
    {
        builder.ToTable("Certificates", t => t.HasCheckConstraint("CK_Certificates_Data_IsJson", "ISJSON([Data]) = 1"));
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();
        builder.HasIndex(c => c.CommandId).IsUnique();
        builder.Property(c => c.Number).HasMaxLength(30);
        builder.HasIndex(c => c.Number).IsUnique();
        builder.Property(c => c.VerificationCode).HasMaxLength(12).IsFixedLength();
        builder.HasIndex(c => c.VerificationCode).IsUnique();
        builder.Property(c => c.TemplateCode).HasMaxLength(64);
        builder.Property(c => c.Title).HasConversion(v => v.ToJson(), v => LocalizedText.FromJson(v)).HasColumnType("nvarchar(max)");
        builder.Property(c => c.HolderName).HasConversion(v => v.ToJson(), v => LocalizedText.FromJson(v)).HasColumnType("nvarchar(max)");
        builder.HasIndex(c => c.ApplicationId);
        builder.HasIndex(c => c.RegistryItemId);
        builder.Property(c => c.OwnerUserId).HasMaxLength(200);
        builder.HasIndex(c => c.OwnerUserId);
        builder.HasIndex(c => c.OrganizationId);
        builder.Property(c => c.Data).HasColumnType("nvarchar(max)");
        builder.Property(c => c.Html).HasColumnType("nvarchar(max)");
        builder.Property(c => c.StorageKey).HasMaxLength(300);
        builder.Property(c => c.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(c => c.StatusReason).HasMaxLength(500);
    }
}

internal sealed class CertificateTemplateRepository(DocumentsDbContext db) : ICertificateTemplateRepository
{
    public async Task<CertificateTemplate?> GetAsync(string code, CancellationToken cancellationToken) =>
        db.CertificateTemplates.Local.FirstOrDefault(t => t.Id == code) ?? await db.CertificateTemplates.FirstOrDefaultAsync(t => t.Id == code, cancellationToken);

    public async Task<IReadOnlyList<CertificateTemplate>> ListAsync(CancellationToken cancellationToken) => await db.CertificateTemplates.AsNoTracking().ToListAsync(cancellationToken);

    public void Add(CertificateTemplate template) => db.CertificateTemplates.Add(template);
}

internal sealed class CertificateRepository(DocumentsDbContext db) : ICertificateRepository
{
    public Task<Certificate?> GetAsync(Guid id, CancellationToken cancellationToken) => db.Certificates.FirstOrDefaultAsync(c => c.Id == id, cancellationToken);

    public Task<bool> ExistsForCommandAsync(Guid commandId, CancellationToken cancellationToken) => db.Certificates.AnyAsync(c => c.CommandId == commandId, cancellationToken);

    public Task<Certificate?> GetByVerificationCodeAsync(string code, CancellationToken cancellationToken) =>
        db.Certificates.AsNoTracking().FirstOrDefaultAsync(c => c.VerificationCode == code, cancellationToken);

    public async Task<IReadOnlyList<Certificate>> ListForItemAsync(Guid registryItemId, CancellationToken cancellationToken) =>
        await db.Certificates.Where(c => c.RegistryItemId == registryItemId).ToListAsync(cancellationToken);

    public IQueryable<Certificate> Query() => db.Certificates.AsNoTracking();

    public IQueryable<Certificate> QueryForOwner(string userId, IReadOnlyCollection<Guid> organizationIds)
    {
        var orgs = organizationIds.ToList();
        return db.Certificates.AsNoTracking()
            .Where(c => (c.OrganizationId == null && c.OwnerUserId == userId) || (c.OrganizationId != null && orgs.Contains(c.OrganizationId.Value)));
    }

    public async Task<string> NextNumberAsync(int year, CancellationToken cancellationToken)
    {
        // A plain command: EF's SqlQuery wraps SQL in a sub-query, where SQL Server refuses NEXT VALUE FOR.
        var connection = db.Database.GetDbConnection();
        if (connection.State != System.Data.ConnectionState.Open)
        {
            await db.Database.OpenConnectionAsync(cancellationToken); // closed again with the context
        }

        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT NEXT VALUE FOR [documents].[CertificateNumbers]";
        command.Transaction = db.Database.CurrentTransaction is { } transaction
            ? Microsoft.EntityFrameworkCore.Storage.DbContextTransactionExtensions.GetDbTransaction(transaction)
            : null;
        var next = Convert.ToInt64(await command.ExecuteScalarAsync(cancellationToken), System.Globalization.CultureInfo.InvariantCulture);
        return $"CRT-{year}-{next:D6}";
    }

    public void Add(Certificate certificate) => db.Certificates.Add(certificate);
}
