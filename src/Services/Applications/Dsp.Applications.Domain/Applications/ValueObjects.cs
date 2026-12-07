using Dsp.Platform.Domain.Localization;

namespace Dsp.Applications.Domain.Applications;

/// <summary>Who applied. Captured from the citizen's token at submission time.</summary>
public sealed record Applicant(string UserId, LocalizedText Name, string? EmiratesId, string? Email);

/// <summary>
/// The organisation an application was made for (checked with the Registry at submission), at the profile version current
/// then, so later profile changes never alter what was applied for.
/// </summary>
public sealed record OnBehalfOf(Guid OrganizationId, int Version, LocalizedText Name);

/// <summary>The registry item an application is about (renewal, amendment, cancellation…), checked to be held by the applicant.</summary>
public sealed record SubjectItem(Guid ItemId, string Number, string TypeCode);

/// <summary>
/// The published service version the citizen applied under. Kept with the application so later catalogue
/// versions never change what was submitted or how it is displayed.
/// </summary>
public sealed record ServiceSnapshot(
    Guid ServiceId,
    int Version,
    string Code,
    LocalizedText Name,
    decimal Fee,
    string Currency,
    bool IsActive,
    string? WorkflowDefinitionId,
    string FormSchemaJson,
    string UiSchemaJson,
    string DocumentGroupsJson,
    bool RegistersEntities = false,
    string RulesJson = "[]");

public sealed record StatusChange(ApplicationStatus Status, DateTimeOffset At, string ChangedBy, string? Note)
{
    /// <summary>Reasons given with this status (e.g. picked from the rejection reasons list).</summary>
    public IReadOnlyList<StatusReason>? Reasons { get; init; }

    /// <summary>The process's own status, when it set one.</summary>
    public StatusLabel? Label { get; init; }
}

/// <summary>An immutable copy of the application data at a point in time (audit trail).</summary>
public sealed record DataRevision(int Revision, string Data, DateTimeOffset At, string By);

/// <summary>
/// One flattened, normalised value of the application (a derived index, rebuilt whenever data changes):
/// lets staff search any field without declaring it. <see cref="Path"/> is slash-separated, e.g. "student/fullName", "siblings/0/name".
/// </summary>
[Dsp.Platform.Domain.NotAudited]
public sealed record SearchEntry(string Path, string Value, decimal? Number, DateOnly? Date);
