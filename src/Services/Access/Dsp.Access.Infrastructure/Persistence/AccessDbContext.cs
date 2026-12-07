using Dsp.Access.Domain.Roles;
using Dsp.Platform.Application.Messaging;
using Dsp.Platform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Dsp.Access.Infrastructure.Persistence;

public sealed class AccessDbContext(DbContextOptions<AccessDbContext> options, IDomainEventDispatcher dispatcher)
    : DspDbContext(options, dispatcher)
{
    public const string Schema = "access";

    public DbSet<Role> Roles => Set<Role>();
    public DbSet<RoleAssignment> Assignments => Set<RoleAssignment>();
    public DbSet<Dsp.Access.Domain.Staff.StaffMember> Staff => Set<Dsp.Access.Domain.Staff.StaffMember>();
    public DbSet<Dsp.Access.Domain.Audit.AuditEntry> AuditEntries => Set<Dsp.Access.Domain.Audit.AuditEntry>();
    public DbSet<Dsp.Access.Domain.Audit.ArchivedAuditEntry> AuditArchive => Set<Dsp.Access.Domain.Audit.ArchivedAuditEntry>();
    public DbSet<Dsp.Access.Domain.Audit.AuditRetention> AuditRetention => Set<Dsp.Access.Domain.Audit.AuditRetention>();
    public DbSet<Dsp.Access.Domain.Audit.AuditRetentionRun> AuditRetentionRuns => Set<Dsp.Access.Domain.Audit.AuditRetentionRun>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        base.OnModelCreating(modelBuilder);
    }
}
