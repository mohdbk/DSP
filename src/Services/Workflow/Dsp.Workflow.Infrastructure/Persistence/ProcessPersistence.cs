using Dsp.Platform.Domain.Localization;
using Dsp.Workflow.Application.Abstractions;
using Dsp.Workflow.Domain.Processes;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dsp.Workflow.Infrastructure.Persistence;

internal sealed class WorkflowProcessConfiguration : IEntityTypeConfiguration<WorkflowProcess>
{
    private static readonly ValueComparer<LocalizedText?> TextComparer =
        new((a, b) => Equals(a, b), t => t == null ? 0 : t.GetHashCode(), t => t);

    // Definitions are immutable records; compare by their JSON so EF notices replaced drafts.
    private static readonly ValueComparer<ProcessDefinition> DefinitionComparer = new(
        (a, b) => ProcessJson.Serialize(a!) == ProcessJson.Serialize(b!),
        d => ProcessJson.Serialize(d).GetHashCode(StringComparison.Ordinal),
        d => d);

    public void Configure(EntityTypeBuilder<WorkflowProcess> builder)
    {
        builder.ToTable("Processes");
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).HasMaxLength(64).ValueGeneratedNever();
        builder.Property(p => p.UpdatedBy).HasMaxLength(200);
        builder.Property(p => p.Name)
            .HasConversion(t => t!.ToJson(), json => LocalizedText.FromJson(json))
            .HasColumnType("nvarchar(max)")
            .Metadata.SetValueComparer(TextComparer);
        builder.Property(p => p.Description)
            .HasConversion(t => t == null ? null : t.ToJson(), json => json == null ? null : LocalizedText.FromJson(json))
            .HasColumnType("nvarchar(max)")
            .Metadata.SetValueComparer(TextComparer);

        builder.Ignore(p => p.Versions);
        builder.Ignore(p => p.Draft);
        builder.Ignore(p => p.Published);

        builder.OwnsMany<ProcessVersion>("_versions", v =>
        {
            v.ToTable("ProcessVersions", t => t.HasCheckConstraint("CK_ProcessVersions_DefinitionIsJson", "ISJSON([Definition]) = 1"));
            v.WithOwner().HasForeignKey(x => x.ProcessId);
            v.HasKey(x => new { x.ProcessId, x.Version });
            v.Property(x => x.ProcessId).HasMaxLength(64);
            v.Property(x => x.Version).ValueGeneratedNever();
            v.Property(x => x.State).HasConversion<string>().HasMaxLength(10);
            v.Property(x => x.CreatedBy).HasMaxLength(200);
            v.Property(x => x.PublishedBy).HasMaxLength(200);
            v.Property(x => x.Definition)
                .HasConversion(d => ProcessJson.Serialize(d), json => ProcessJson.Deserialize(json), DefinitionComparer)
                .HasColumnType("nvarchar(max)");
        });
    }
}

internal sealed class ProcessRepository(WorkflowDbContext db) : IProcessRepository
{
    public async Task<WorkflowProcess?> GetAsync(string id, CancellationToken cancellationToken) =>
        db.Processes.Local.FirstOrDefault(p => p.Id == id)
        ?? await db.Processes.FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

    public async Task<IReadOnlyList<WorkflowProcess>> ListAsync(CancellationToken cancellationToken) =>
        await db.Processes.AsNoTracking().ToListAsync(cancellationToken);

    public Task<bool> ExistsAsync(string id, CancellationToken cancellationToken) =>
        db.Processes.AnyAsync(p => p.Id == id, cancellationToken);

    public void Add(WorkflowProcess process) => db.Processes.Add(process);
}
