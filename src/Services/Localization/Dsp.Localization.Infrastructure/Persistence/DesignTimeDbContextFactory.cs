using Dsp.Platform.Application.Messaging;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.DependencyInjection;

namespace Dsp.Localization.Infrastructure.Persistence;

/// <summary>Used only by `dotnet ef` (migrations); the running app gets its connection string from Aspire.</summary>
internal sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<LocalizationDbContext>
{
    public LocalizationDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<LocalizationDbContext>()
            .UseSqlServer("Server=localhost;Database=dsp-localization;Trusted_Connection=True;TrustServerCertificate=True")
            .Options;
        return new LocalizationDbContext(options, new DomainEventDispatcher(new ServiceCollection().BuildServiceProvider()));
    }
}
