using Dsp.Platform.Application.Messaging;
using Dsp.Platform.Infrastructure.Persistence;
using Dsp.Workflow.Application.Abstractions;
using Dsp.Workflow.Domain.Processes;
using Dsp.Workflow.Domain.Tasks;
using Microsoft.EntityFrameworkCore;

namespace Dsp.Workflow.Infrastructure.Persistence;

/// <summary>DSP's own tables (task inbox, Studio processes + outbox/inbox). Elsa keeps its tables in the same database under the "Elsa" schema.</summary>
public sealed class WorkflowDbContext(DbContextOptions<WorkflowDbContext> options, IDomainEventDispatcher dispatcher)
    : DspDbContext(options, dispatcher)
{
    public const string Schema = "workflow";

    public DbSet<HumanTask> HumanTasks => Set<HumanTask>();

    /// <summary>Service Studio processes and their versions (the source of truth; Elsa holds compiled copies).</summary>
    public DbSet<WorkflowProcess> Processes => Set<WorkflowProcess>();

    /// <summary>Latest data of applications with workflows (see <see cref="IApplicationDataStore"/>).</summary>
    public DbSet<ApplicationDataRecord> ApplicationData => Set<ApplicationDataRecord>();

    public DbSet<Dsp.Workflow.Domain.Calendar.WorkingCalendar> WorkingCalendars => Set<Dsp.Workflow.Domain.Calendar.WorkingCalendar>();

    public DbSet<Dsp.Workflow.Domain.Timers.WorkflowTimer> WorkflowTimers => Set<Dsp.Workflow.Domain.Timers.WorkflowTimer>();

    public DbSet<QueueSettings> QueueSettings => Set<QueueSettings>();

    public DbSet<Dsp.Workflow.Domain.Connectors.RestConnector> RestConnectors => Set<Dsp.Workflow.Domain.Connectors.RestConnector>();

    /// <summary>Answers of external call steps (see <see cref="IStepResultStore"/>).</summary>
    public DbSet<StepResultRecord> StepResults => Set<StepResultRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        base.OnModelCreating(modelBuilder);
        modelBuilder.Entity<ApplicationDataRecord>(b =>
        {
            b.ToTable("ApplicationData", t => t.HasCheckConstraint("CK_ApplicationData_IsJson", "ISJSON([Data]) = 1"));
            b.HasKey(x => x.ApplicationId);
            b.Property(x => x.ApplicationId).ValueGeneratedNever();
            b.Property(x => x.Data).HasColumnType("nvarchar(max)");
        });
    }
}

public sealed class ApplicationDataRecord
{
    public Guid ApplicationId { get; set; }
    public string Data { get; set; } = "{}";
    public DateTimeOffset UpdatedAt { get; set; }
}

internal sealed class ApplicationDataStore(WorkflowDbContext db) : IApplicationDataStore
{
    public async Task<string?> GetAsync(Guid applicationId, CancellationToken cancellationToken) =>
        (await db.ApplicationData.AsNoTracking().FirstOrDefaultAsync(x => x.ApplicationId == applicationId, cancellationToken))?.Data;

    public async Task SetAsync(Guid applicationId, string data, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var json = string.IsNullOrWhiteSpace(data) ? "{}" : data;
        if (await db.ApplicationData.FirstOrDefaultAsync(x => x.ApplicationId == applicationId, cancellationToken) is { } existing)
        {
            (existing.Data, existing.UpdatedAt) = (json, now);
        }
        else
        {
            db.ApplicationData.Add(new ApplicationDataRecord { ApplicationId = applicationId, Data = json, UpdatedAt = now });
        }
    }
}
