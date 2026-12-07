using Dsp.Applications.Application.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace Dsp.Applications.Infrastructure.Persistence;

/// <summary>DSP-{year}-{000000} from a SQL Server sequence: unique, gap-tolerant, no locking.</summary>
internal sealed class SqlReferenceNumberGenerator(ApplicationsDbContext db, TimeProvider clock) : IReferenceNumberGenerator
{
    public async Task<string> NextAsync(CancellationToken cancellationToken)
    {
        // Materialise without LINQ operators: EF would otherwise wrap the SQL in a derived table,
        // and SQL Server does not allow NEXT VALUE FOR inside derived tables.
        var values = await db.Database
            .SqlQueryRaw<long>($"SELECT NEXT VALUE FOR [{ApplicationsDbContext.Schema}].[{ApplicationsDbContext.ReferenceSequence}] AS [Value]")
            .ToListAsync(cancellationToken);
        var next = values.Single();
        return $"DSP-{clock.GetUtcNow().Year}-{next:D6}";
    }
}
