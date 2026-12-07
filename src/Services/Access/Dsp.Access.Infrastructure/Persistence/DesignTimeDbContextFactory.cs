using Dsp.Platform.Application.Messaging;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.DependencyInjection;

namespace Dsp.Access.Infrastructure.Persistence;

/// <summary>Used only by `dotnet ef` (migrations); the running app gets its connection string from Aspire.</summary>
internal sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<AccessDbContext>
{
    public AccessDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<AccessDbContext>()
            .UseSqlServer("Server=localhost;Database=dsp-access;Trusted_Connection=True;TrustServerCertificate=True")
            .Options;
        return new AccessDbContext(options, new DomainEventDispatcher(new ServiceCollection().BuildServiceProvider()));
    }
}
