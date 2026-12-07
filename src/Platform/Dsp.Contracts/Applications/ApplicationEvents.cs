namespace Dsp.Contracts.Applications;

// Integration events are the public, versioned API between services.
// Rules: only add optional members; never rename/remove — publish a V2 record instead.
// Localised values are maps of language code → text (e.g. { "ar": "…", "en": "…" }).

/// <summary>A citizen submitted an application. Starts the service's workflow.</summary>
public sealed record ApplicationSubmitted(
    Guid ApplicationId,
    string ReferenceNumber,
    Guid ServiceId,
    int ServiceVersion,
    string ServiceCode,
    IReadOnlyDictionary<string, string> ServiceName,
    decimal Fee,
    string Currency,
    string? WorkflowDefinitionId,
    Applicant Applicant,
    DateTimeOffset SubmittedAt)
{
    /// <summary>Set when the citizen applied on behalf of an organisation they represent.</summary>
    public OrganizationRef? OnBehalfOf { get; init; }

    /// <summary>The registry item the application is about (renewal, amendment, cancellation, a branch of…), if any.</summary>
    public Guid? RegistryItemId { get; init; }

    /// <summary>The submitted data (JSON object), so the workflow can use it (e.g. what an issued licence certifies).</summary>
    public string? Data { get; init; }
}

/// <summary>An organisation at the profile version current when the application was submitted.</summary>
public sealed record OrganizationRef(Guid OrganizationId, int Version, IReadOnlyDictionary<string, string> Name);

/// <summary>The citizen corrected and resubmitted an application that was returned for correction.</summary>
public sealed record ApplicationResubmitted(Guid ApplicationId, string ReferenceNumber, DateTimeOffset ResubmittedAt)
{
    /// <summary>The corrected data (JSON object).</summary>
    public string? Data { get; init; }
}

/// <summary>The citizen cancelled the application. Running workflows should stop.</summary>
public sealed record ApplicationCancelled(Guid ApplicationId, string ReferenceNumber, DateTimeOffset CancelledAt);

/// <summary>The application moved to a new status.</summary>
public sealed record ApplicationStatusChanged(
    Guid ApplicationId,
    string ReferenceNumber,
    IReadOnlyDictionary<string, string> ServiceName,
    Applicant Applicant,
    string PreviousStatus,
    string NewStatus,
    string? Note,
    DateTimeOffset ChangedAt,
    IReadOnlyList<Dsp.Contracts.Workflow.DecisionReason>? Reasons = null,
    Dsp.Contracts.Workflow.ApplicationStatusLabel? Label = null);

public sealed record Applicant(
    string UserId,
    IReadOnlyDictionary<string, string> Name,
    string? EmiratesId,
    string? Email);
