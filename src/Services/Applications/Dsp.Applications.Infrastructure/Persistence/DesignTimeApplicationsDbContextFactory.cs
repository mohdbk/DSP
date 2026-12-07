using Dsp.Platform.Application.Messaging;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.DependencyInjection;

namespace Dsp.Applications.Infrastructure.Persistence;

/// <summary>Used only by `dotnet ef` (no running host, no real connection needed to add migrations).</summary>
internal sealed class DesignTimeApplicationsDbContextFactory : IDesignTimeDbContextFactory<ApplicationsDbContext>
{
    public ApplicationsDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<ApplicationsDbContext>()
            .UseSqlServer("Server=localhost;Database=dsp-applications;Trusted_Connection=True;TrustServerCertificate=True",
                sql => sql.MigrationsAssembly(typeof(ApplicationsDbContext).Assembly.FullName))
            .Options;

        return new ApplicationsDbContext(options, new DomainEventDispatcher(new ServiceCollection().BuildServiceProvider()));
    }
}
