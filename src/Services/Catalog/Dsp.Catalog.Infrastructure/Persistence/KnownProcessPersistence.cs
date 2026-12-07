using Dsp.Catalog.Application.Abstractions;
using Dsp.Catalog.Domain.Workflows;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dsp.Catalog.Infrastructure.Persistence;

internal sealed class KnownProcessConfiguration : IEntityTypeConfiguration<KnownProcess>
{
    public void Configure(EntityTypeBuilder<KnownProcess> builder)
    {
        builder.ToTable("KnownProcesses");
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).HasMaxLength(64).ValueGeneratedNever();
        builder.Property(p => p.Name).HasLocalizedJson();
    }
}

internal sealed class KnownProcessRepository(CatalogDbContext db) : IKnownProcessRepository
{
    public async Task<KnownProcess?> GetAsync(string id, CancellationToken cancellationToken) =>
        db.KnownProcesses.Local.FirstOrDefault(p => p.Id == id) ?? await db.KnownProcesses.FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

    public async Task<IReadOnlyList<KnownProcess>> ListAsync(CancellationToken cancellationToken) =>
        await db.KnownProcesses.AsNoTracking().ToListAsync(cancellationToken);

    public void Add(KnownProcess process) => db.KnownProcesses.Add(process);
}
