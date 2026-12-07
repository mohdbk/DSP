using Dsp.Platform.Application.Lists;
using Dsp.Applications.Domain.Applications;
using Dsp.Applications.Application.Abstractions;
using Dsp.Applications.Application.Applications;
using Dsp.Applications.Domain.Applications;
using Dsp.Platform.Application.Messaging;
using Dsp.Platform.Domain;
using Dsp.Platform.Domain.Localization;
using Dsp.Platform.Domain.Text;

namespace Dsp.Applications.Application.Backoffice;

public sealed record BackofficeApplicationDto(
    Guid Id, string ReferenceNumber, Guid ServiceId, LocalizedText ServiceName, ApplicationStatus Status, PaymentStatus PaymentStatus,
    decimal Fee, string Currency, LocalizedText ApplicantName, string? ApplicantEmiratesId, DateTimeOffset SubmittedAt, DateTimeOffset UpdatedAt)
{
    /// <summary>The process's own name for the status (officers' name); null = the stage's standard name.</summary>
    public LocalizedText? StatusName { get; init; }
}


/// <param name="Fields">field.{path}=value query parameters, path as slash-separated JSON path.</param>
/// <param name="Sort">"newest" (default) or "oldest" by submission date.</param>
public sealed record SearchApplicationsQuery(ListRequest List) : IQuery<ListPage<BackofficeApplicationDto>>;

/// <summary>Sortable / filterable fields of application lists (staff and citizen).</summary>
public static class ApplicationLists
{
    public static ListSpec<ServiceApplication> Spec(IApplicationRepository repository) => new ListSpec<ServiceApplication>()
        // Terms keep their dashes (reference numbers are indexed as "dsp-2026-000001"); the repository also tries the
        // dash-less form so "784-1990-…" matches Emirates IDs, which are indexed without dashes.
        .Search((q, text) => repository.Search(q, [.. SearchNormalizer.Normalize(text).Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Where(t => t.Trim('-').Length > 0).Take(5)]))
        .Sort("submittedAt", a => a.SubmittedAt)
        .Sort("updatedAt", a => a.UpdatedAt)
        .Sort("referenceNumber", a => a.ReferenceNumber)
        .Sort("status", a => a.Status)
        .DefaultSort("-submittedAt")
        .FilterEnum("status", (ServiceApplication a) => a.Status)
        .FilterEnum("paymentStatus", (ServiceApplication a) => a.PaymentStatus)
        .Filter("serviceId", (q, values) =>
        {
            var ids = values.Select(v => Guid.TryParse(v, out var id) ? id : Guid.Empty).ToList();
            return q.Where(a => ids.Contains(a.Service.ServiceId));
        })
        .Filter("applicantType", (q, values) => values[0] == "organization" ? q.Where(a => a.OnBehalfOf != null) : q.Where(a => a.OnBehalfOf == null))
        // f.data.<path>=value filters on any value of the form data, e.g. f.data.student/fullName=ahmed
        .FilterPrefix("data.", (q, path, values) => repository.WhereData(q, path.Trim('/'), SearchNormalizer.Normalize(values[0])))
        .RangeDate("submittedAt", a => a.SubmittedAt)
        .Facet("status", a => a.Status)
        .Facet("paymentStatus", a => a.PaymentStatus)
        .Facet("serviceId", a => a.Service.ServiceId);
}

internal sealed class SearchApplicationsHandler(IApplicationRepository repository, IListExecutor lists) : IQueryHandler<SearchApplicationsQuery, ListPage<BackofficeApplicationDto>>
{
    public async Task<Result<ListPage<BackofficeApplicationDto>>> Handle(SearchApplicationsQuery query, CancellationToken cancellationToken)
    {
        var page = await lists.ExecuteAsync(repository.Query(), ApplicationLists.Spec(repository), query.List, repository.ListColumns, cancellationToken);
        return page.IsFailure ? page.Error : page.Value.Map(a => new BackofficeApplicationDto(
            a.Id, a.ReferenceNumber, a.ServiceId, a.ServiceName, a.Status, a.PaymentStatus,
            a.Fee, a.Currency, a.ApplicantName, a.ApplicantEmiratesId, a.SubmittedAt, a.UpdatedAt) { StatusName = a.StatusLabel?.Internal });
    }
}

public sealed record GetApplicationForStaffQuery(Guid Id) : IQuery<ApplicationDetailDto>;

internal sealed class GetApplicationForStaffHandler(IApplicationRepository repository) : IQueryHandler<GetApplicationForStaffQuery, ApplicationDetailDto>
{
    public async Task<Result<ApplicationDetailDto>> Handle(GetApplicationForStaffQuery query, CancellationToken cancellationToken) =>
        await repository.GetAsync(query.Id, cancellationToken) is { } a ? a.ToDetail(forStaff: true) : ApplicationErrors.NotFound(query.Id);
}

public sealed record DashboardDto(IReadOnlyDictionary<ApplicationStatus, int> CountsByStatus, int SubmittedToday, int AwaitingReview);

public sealed record GetDashboardQuery : IQuery<DashboardDto>;

internal sealed class GetDashboardHandler(IApplicationRepository repository, TimeProvider clock) : IQueryHandler<GetDashboardQuery, DashboardDto>
{
    private static readonly TimeSpan UaeOffset = TimeSpan.FromHours(4); // Gulf Standard Time, no DST

    public async Task<Result<DashboardDto>> Handle(GetDashboardQuery query, CancellationToken cancellationToken)
    {
        var counts = await repository.CountByStatusAsync(cancellationToken);
        foreach (var status in Enum.GetValues<ApplicationStatus>())
        {
            counts.TryAdd(status, 0);
        }

        var nowUae = clock.GetUtcNow().ToOffset(UaeOffset);
        var today = await repository.CountSubmittedSinceAsync(new DateTimeOffset(nowUae.Date, UaeOffset), cancellationToken);
        return new DashboardDto(counts, today, counts[ApplicationStatus.UnderReview]);
    }
}
