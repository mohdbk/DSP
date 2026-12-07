using System.Text.Json;
using Dsp.Applications.Domain.Applications;
using Dsp.Platform.Domain;
using Dsp.Platform.Domain.Localization;

namespace Dsp.Applications.Application.Abstractions;

public interface IApplicationRepository
{
    /// <summary>Read-only query over all applications, for lists.</summary>
    IQueryable<ServiceApplication> Query();

    /// <summary>The citizen's own applications (for themselves) and those made for any of <paramref name="organizationIds"/>.</summary>
    IQueryable<ServiceApplication> QueryForCitizen(string userId, IReadOnlyCollection<Guid> organizationIds);

    /// <summary>Applications whose search index contains every term (reference numbers, names, Emirates IDs, form values).</summary>
    IQueryable<ServiceApplication> Search(IQueryable<ServiceApplication> query, IReadOnlyList<string> terms);

    /// <summary>Applications whose form value at <paramref name="path"/> starts with <paramref name="value"/> (normalised).</summary>
    IQueryable<ServiceApplication> WhereData(IQueryable<ServiceApplication> query, string path, string value);

    /// <summary>The list columns of an application (no JSON, revisions or index rows are loaded).</summary>
    System.Linq.Expressions.Expression<Func<ServiceApplication, ApplicationListItem>> ListColumns { get; }

    Task<ServiceApplication?> GetAsync(Guid id, CancellationToken cancellationToken);
    Task<Dictionary<ApplicationStatus, int>> CountByStatusAsync(CancellationToken cancellationToken);
    Task<int> CountSubmittedSinceAsync(DateTimeOffset since, CancellationToken cancellationToken);
    void Add(ServiceApplication application);
}

/// <summary>Drafts of applications being filled in (one per citizen and service).</summary>
public interface IApplicationDraftRepository
{
    Task<ApplicationDraft?> GetAsync(string userId, Guid serviceId, CancellationToken cancellationToken);
    IQueryable<ApplicationDraft> QueryForUser(string userId);
    void Add(ApplicationDraft draft);
    void Remove(ApplicationDraft draft);
}

/// <summary>Read model for lists, projected straight from the projection columns (no JSON, revisions or index rows).</summary>
public sealed record ApplicationListItem(
    Guid Id, string ReferenceNumber, Guid ServiceId, LocalizedText ServiceName, ApplicationStatus Status,
    PaymentStatus PaymentStatus, Guid? PaymentId, decimal AmountDue, decimal Fee, string Currency, string? LastNote,
    LocalizedText ApplicantName, string? ApplicantEmiratesId, DateTimeOffset SubmittedAt, DateTimeOffset UpdatedAt,
    LocalizedText? OrganizationName = null, StatusLabel? StatusLabel = null);

/// <summary>Reads the current published version of a service from the Catalog service.</summary>
public interface ICatalogClient
{
    Task<ServiceSnapshot?> GetPublishedServiceAsync(Guid serviceId, CancellationToken cancellationToken);
}

/// <summary>
/// Checks with the Registry who an application is for: the signed-in citizen alone, or an organisation they may act for
/// this service, optionally about an item they (or it) hold. Uses the citizen's own credentials.
/// </summary>
public interface IRegistryClient
{
    Task<Result<ApplicantContext>> ResolveAsync(Guid? organizationId, string serviceCode, Guid? itemId, CancellationToken cancellationToken);

    /// <summary>Checks the data of an entity registration application (identifiers, duplicates, profile, chosen role) before submission.</summary>
    Task<Result> CheckEntityRegistrationAsync(string serviceCode, string data, CancellationToken cancellationToken);
}

public sealed record ApplicantContext(OnBehalfOf? OnBehalfOf, SubjectItem? SubjectItem);

public interface IReferenceNumberGenerator
{
    Task<string> NextAsync(CancellationToken cancellationToken);
}

/// <summary>Validates application data against the service version's JSON Schema (draft-07). Returns the canonical JSON.</summary>
public interface IFormDataValidator
{
    Task<Result<string>> ValidateAsync(string schemaJson, JsonElement data, CancellationToken cancellationToken);
}
