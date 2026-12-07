using Dsp.Applications.Application.Abstractions;
using Dsp.Applications.Domain.Applications;
using Microsoft.EntityFrameworkCore;

namespace Dsp.Applications.Infrastructure.Persistence;

internal sealed class ApplicationRepository(ApplicationsDbContext db) : IApplicationRepository
{
    public async Task<ServiceApplication?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        // Change tracker first: domain-event handlers look up aggregates that are added but not saved yet.
        db.Applications.Local.FirstOrDefault(a => a.Id == id)
        ?? await db.Applications.AsSplitQuery().FirstOrDefaultAsync(a => a.Id == id, cancellationToken);

    public IQueryable<ServiceApplication> Query() => db.Applications.AsNoTracking();

    public IQueryable<ServiceApplication> QueryForCitizen(string userId, IReadOnlyCollection<Guid> organizationIds)
    {
        var orgIds = organizationIds.ToList();
        return db.Applications.AsNoTracking()
            .Where(a => (a.OnBehalfOf == null && a.Applicant.UserId == userId) || (a.OnBehalfOf != null && orgIds.Contains(a.OnBehalfOf.OrganizationId)));
    }

    public IQueryable<ServiceApplication> Search(IQueryable<ServiceApplication> query, IReadOnlyList<string> terms)
    {
        foreach (var term in terms)
        {
            var compact = term.Replace("-", string.Empty, StringComparison.Ordinal);
            query = query.Where(a => EF.Property<List<SearchEntry>>(a, "_searchEntries").Any(e => e.Value.Contains(term) || e.Value.Contains(compact)));
        }

        return query;
    }

    public IQueryable<ServiceApplication> WhereData(IQueryable<ServiceApplication> query, string path, string value) =>
        query.Where(a => EF.Property<List<SearchEntry>>(a, "_searchEntries").Any(e => e.Path == path && e.Value.StartsWith(value)));

    public System.Linq.Expressions.Expression<Func<ServiceApplication, ApplicationListItem>> ListColumns { get; } = a => new ApplicationListItem(
        a.Id, a.ReferenceNumber, a.Service.ServiceId, a.Service.Name, a.Status, a.PaymentStatus, a.PaymentId,
        a.AmountDue, a.Service.Fee, a.Service.Currency, a.LastNote, a.Applicant.Name, a.Applicant.EmiratesId,
        a.SubmittedAt, a.UpdatedAt, a.OnBehalfOf != null ? a.OnBehalfOf.Name : null, a.StatusLabel);

    public async Task<Dictionary<ApplicationStatus, int>> CountByStatusAsync(CancellationToken cancellationToken) =>
        await db.Applications.GroupBy(a => a.Status).Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Count, cancellationToken);

    public Task<int> CountSubmittedSinceAsync(DateTimeOffset since, CancellationToken cancellationToken) =>
        db.Applications.CountAsync(a => a.SubmittedAt >= since, cancellationToken);

    public void Add(ServiceApplication application) => db.Applications.Add(application);
}

internal sealed class ApplicationDraftRepository(ApplicationsDbContext db) : IApplicationDraftRepository
{
    public Task<ApplicationDraft?> GetAsync(string userId, Guid serviceId, CancellationToken cancellationToken) =>
        db.Drafts.FirstOrDefaultAsync(d => d.UserId == userId && d.ServiceId == serviceId, cancellationToken);

    public IQueryable<ApplicationDraft> QueryForUser(string userId) => db.Drafts.AsNoTracking().Where(d => d.UserId == userId);

    public void Add(ApplicationDraft draft) => db.Drafts.Add(draft);

    public void Remove(ApplicationDraft draft) => db.Drafts.Remove(draft);
}
