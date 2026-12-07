using Dsp.Documents.Application.Documents;
using Dsp.Documents.Domain.Documents;
using Dsp.Platform.Application.Messaging;
using Dsp.Platform.Domain.Localization;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Dsp.Platform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dsp.Documents.Infrastructure.Persistence;

public sealed class DocumentsDbContext(DbContextOptions<DocumentsDbContext> options, IDomainEventDispatcher dispatcher)
    : DspDbContext(options, dispatcher)
{
    public DbSet<Document> Documents => Set<Document>();
    public DbSet<ApplicationOwnership> ApplicationOwnerships => Set<ApplicationOwnership>();
    public DbSet<Dsp.Documents.Domain.Certificates.CertificateTemplate> CertificateTemplates => Set<Dsp.Documents.Domain.Certificates.CertificateTemplate>();
    public DbSet<Dsp.Documents.Domain.Certificates.Certificate> Certificates => Set<Dsp.Documents.Domain.Certificates.Certificate>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("documents");
        modelBuilder.HasSequence<long>("CertificateNumbers").StartsAt(1).IncrementsBy(1);
        base.OnModelCreating(modelBuilder);
    }
}

internal sealed class DocumentConfiguration : IEntityTypeConfiguration<Document>
{
    public void Configure(EntityTypeBuilder<Document> builder)
    {
        builder.ToTable("Documents");
        builder.HasKey(d => d.Id);
        builder.Property(d => d.Id).ValueGeneratedNever();
        builder.HasIndex(d => d.ApplicationId);
        builder.Property(d => d.OwnerId).HasMaxLength(200);
        builder.Property(d => d.DocumentType).HasMaxLength(50);
        builder.Property(d => d.FileName).HasMaxLength(255);
        builder.Property(d => d.ContentType).HasMaxLength(100);
        builder.Property(d => d.StorageKey).HasMaxLength(300);
        builder.Property(d => d.Sha256).HasMaxLength(64).IsFixedLength();
        builder.Property(d => d.DocumentTypeName)
            .HasConversion(v => v.ToJson(), v => LocalizedText.FromJson(v),
                new ValueComparer<LocalizedText>((a, b) => Equals(a, b), v => v.GetHashCode(), v => LocalizedText.FromJson(v.ToJson())))
            .HasColumnType("nvarchar(max)");
    }
}

internal sealed class ApplicationOwnershipConfiguration : IEntityTypeConfiguration<ApplicationOwnership>
{
    public void Configure(EntityTypeBuilder<ApplicationOwnership> builder)
    {
        builder.ToTable("ApplicationOwnerships");
        builder.HasKey(o => o.ApplicationId);
        builder.Property(o => o.ApplicationId).ValueGeneratedNever();
        builder.Property(o => o.OwnerId).HasMaxLength(200);
        builder.Property(o => o.ServiceCode).HasMaxLength(50);
    }
}

internal sealed class DocumentRepository(DocumentsDbContext db) : IDocumentRepository
{
    public Task<Document?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        db.Documents.AsNoTracking().FirstOrDefaultAsync(d => d.Id == id, cancellationToken);

    public async Task<IReadOnlyList<Document>> ListByApplicationAsync(Guid applicationId, CancellationToken cancellationToken) =>
        await db.Documents.AsNoTracking().Where(d => d.ApplicationId == applicationId).OrderBy(d => d.UploadedAt).ToListAsync(cancellationToken);

    public void Add(Document document) => db.Documents.Add(document);

    public Task<ApplicationOwnership?> GetOwnershipAsync(Guid applicationId, CancellationToken cancellationToken) =>
        db.ApplicationOwnerships.AsNoTracking().FirstOrDefaultAsync(o => o.ApplicationId == applicationId, cancellationToken);

    public async Task AddOwnershipIfMissingAsync(ApplicationOwnership ownership, CancellationToken cancellationToken)
    {
        if (!await db.ApplicationOwnerships.AnyAsync(o => o.ApplicationId == ownership.ApplicationId, cancellationToken))
        {
            db.ApplicationOwnerships.Add(ownership);
        }
    }
}
