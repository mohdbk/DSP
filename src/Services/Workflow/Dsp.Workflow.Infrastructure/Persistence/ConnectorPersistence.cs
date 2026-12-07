using Dsp.Platform.Infrastructure.Persistence;
using Dsp.Platform.Domain.Localization;
using Dsp.Workflow.Application.Abstractions;
using Dsp.Workflow.Domain.Connectors;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dsp.Workflow.Infrastructure.Persistence;

internal sealed class RestConnectorConfiguration : IEntityTypeConfiguration<RestConnector>
{
    public void Configure(EntityTypeBuilder<RestConnector> builder)
    {
        builder.ToTable("RestConnectors");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).HasColumnName("Code").HasMaxLength(64);
        builder.Property(c => c.Name).HasConversion(t => t.ToJson(), json => LocalizedText.FromJson(json)).HasColumnType("nvarchar(max)");
        builder.Property(c => c.BaseUrl).HasMaxLength(500);
        builder.Property(c => c.Headers).HasJsonConversion();
        builder.Property(c => c.UpdatedBy).HasMaxLength(200);
    }
}

internal sealed class RestConnectorRepository(WorkflowDbContext db) : IRestConnectorRepository
{
    public async Task<RestConnector?> GetAsync(string code, CancellationToken cancellationToken) =>
        db.RestConnectors.Local.FirstOrDefault(c => c.Id == code) ?? await db.RestConnectors.FirstOrDefaultAsync(c => c.Id == code, cancellationToken);

    public async Task<IReadOnlyList<RestConnector>> ListAsync(CancellationToken cancellationToken) => await db.RestConnectors.AsNoTracking().ToListAsync(cancellationToken);

    public void Add(RestConnector connector) => db.RestConnectors.Add(connector);
}

/// <summary>The latest answer of an external call step for an application.</summary>
public sealed class StepResultRecord
{
    public Guid ApplicationId { get; set; }
    public string StepId { get; set; } = null!;
    public string Result { get; set; } = "{}";
    public DateTimeOffset UpdatedAt { get; set; }
}

internal sealed class StepResultConfiguration : IEntityTypeConfiguration<StepResultRecord>
{
    public void Configure(EntityTypeBuilder<StepResultRecord> builder)
    {
        builder.ToTable("StepResults", t => t.HasCheckConstraint("CK_StepResults_IsJson", "ISJSON([Result]) = 1"));
        builder.HasKey(x => new { x.ApplicationId, x.StepId });
        builder.Property(x => x.StepId).HasMaxLength(100);
        builder.Property(x => x.Result).HasColumnType("nvarchar(max)");
    }
}

internal sealed class StepResultStore(WorkflowDbContext db) : IStepResultStore
{
    public async Task<string?> GetAsync(Guid applicationId, string stepId, CancellationToken cancellationToken) =>
        (await db.StepResults.AsNoTracking().FirstOrDefaultAsync(x => x.ApplicationId == applicationId && x.StepId == stepId, cancellationToken))?.Result;

    public async Task SetAsync(Guid applicationId, string stepId, string json, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (await db.StepResults.FirstOrDefaultAsync(x => x.ApplicationId == applicationId && x.StepId == stepId, cancellationToken) is { } existing)
        {
            (existing.Result, existing.UpdatedAt) = (json, now);
        }
        else
        {
            db.StepResults.Add(new StepResultRecord { ApplicationId = applicationId, StepId = stepId, Result = json, UpdatedAt = now });
        }
    }
}
