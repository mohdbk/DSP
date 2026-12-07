using Dsp.Access.Application.Staff;
using Dsp.Access.Domain.Staff;
using Microsoft.EntityFrameworkCore;

namespace Dsp.Access.Infrastructure.Persistence;

internal sealed class StaffRepository(AccessDbContext db) : IStaffRepository
{
    public Task<StaffMember?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        db.Staff.FirstOrDefaultAsync(s => s.Id == id, cancellationToken);

    // SQL Server's default collation compares user ids case-insensitively, as AD does.
    public Task<StaffMember?> FindByUserIdAsync(string userId, CancellationToken cancellationToken) =>
        db.Staff.FirstOrDefaultAsync(s => s.UserId == userId, cancellationToken);

    public async Task<IReadOnlyList<StaffMember>> ListAsync(CancellationToken cancellationToken) =>
        await db.Staff.AsNoTracking().ToListAsync(cancellationToken);

    public void Add(StaffMember member) => db.Staff.Add(member);
}
