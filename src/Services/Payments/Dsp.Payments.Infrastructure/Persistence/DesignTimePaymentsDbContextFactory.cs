using Dsp.Platform.Application.Messaging;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.DependencyInjection;

namespace Dsp.Payments.Infrastructure.Persistence;

/// <summary>Used only by `dotnet ef` (no running host, no real connection needed to add migrations).</summary>
internal sealed class DesignTimePaymentsDbContextFactory : IDesignTimeDbContextFactory<PaymentsDbContext>
{
    public PaymentsDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<PaymentsDbContext>()
            .UseSqlServer("Server=localhost;Database=dsp-payments;Trusted_Connection=True;TrustServerCertificate=True",
                sql => sql.MigrationsAssembly(typeof(PaymentsDbContext).Assembly.FullName))
            .Options;

        return new PaymentsDbContext(options, new DomainEventDispatcher(new ServiceCollection().BuildServiceProvider()));
    }
}
