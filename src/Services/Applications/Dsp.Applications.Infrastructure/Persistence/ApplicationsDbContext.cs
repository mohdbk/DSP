using Dsp.Applications.Domain.Applications;
using Dsp.Platform.Application.Messaging;
using Dsp.Platform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Dsp.Applications.Infrastructure.Persistence;

public sealed class ApplicationsDbContext(DbContextOptions<ApplicationsDbContext> options, IDomainEventDispatcher dispatcher)
    : DspDbContext(options, dispatcher)
{
    public const string Schema = "applications";
    public const string ReferenceSequence = "ApplicationReferenceNumbers";

    public DbSet<ServiceApplication> Applications => Set<ServiceApplication>();
    public DbSet<ApplicationDraft> Drafts => Set<ApplicationDraft>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.HasSequence<long>(ReferenceSequence).StartsAt(1).IncrementsBy(1);
        base.OnModelCreating(modelBuilder);
    }
}
