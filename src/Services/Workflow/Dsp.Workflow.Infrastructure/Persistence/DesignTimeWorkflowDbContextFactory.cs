using Dsp.Platform.Application.Messaging;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.DependencyInjection;

namespace Dsp.Workflow.Infrastructure.Persistence;

/// <summary>Used only by `dotnet ef` (no running host, no real connection needed to add migrations).</summary>
internal sealed class DesignTimeWorkflowDbContextFactory : IDesignTimeDbContextFactory<WorkflowDbContext>
{
    public WorkflowDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<WorkflowDbContext>()
            .UseSqlServer("Server=localhost;Database=dsp-workflow;Trusted_Connection=True;TrustServerCertificate=True",
                sql => sql.MigrationsAssembly(typeof(WorkflowDbContext).Assembly.FullName))
            .Options;

        return new WorkflowDbContext(options, new DomainEventDispatcher(new ServiceCollection().BuildServiceProvider()));
    }
}
