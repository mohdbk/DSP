using Dsp.Platform.Application.Messaging;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.DependencyInjection;

namespace Dsp.Catalog.Infrastructure.Persistence;

/// <summary>Used only by `dotnet ef` (no running host, no real connection needed to add migrations).</summary>
internal sealed class DesignTimeCatalogDbContextFactory : IDesignTimeDbContextFactory<CatalogDbContext>
{
    public CatalogDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<CatalogDbContext>()
            .UseSqlServer("Server=localhost;Database=dsp-catalog;Trusted_Connection=True;TrustServerCertificate=True",
                sql => sql.MigrationsAssembly(typeof(CatalogDbContext).Assembly.FullName))
            .Options;

        return new CatalogDbContext(options, new DomainEventDispatcher(new ServiceCollection().BuildServiceProvider()));
    }
}
