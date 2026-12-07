using Dsp.Platform.Domain;
using Dsp.Platform.Domain.Localization;

namespace Dsp.Applications.Domain.Applications;

/// <summary>
/// A citizen's application. The submitted data is a JSON document validated against the JSON Schema of the exact
/// service version applied under; every change of data is kept as a revision. After submission the service's
/// <b>workflow</b> (Workflow service) drives the status; this aggregate guards which changes are legal.
/// </summary>
public sealed class ServiceApplication : AggregateRoot<Guid>
{
    private readonly List<StatusChange> _history = [];
    private readonly List<DataRevision> _revisions = [];
    private readonly List<SearchEntry> _searchEntries = [];

    private ServiceApplication() { } // EF Core

    public string ReferenceNumber { get; private set; } = null!;
    public ServiceSnapshot Service { get; private set; } = null!;
    public Applicant Applicant { get; private set; } = null!;

    /// <summary>The organisation applied for; null when the citizen applied for themselves.</summary>
    public OnBehalfOf? OnBehalfOf { get; private set; }

    /// <summary>The registry item the application is about, if any.</summary>
    public SubjectItem? SubjectItem { get; private set; }

    /// <summary>Current application data (JSON object). Earlier versions are in <see cref="Revisions"/>.</summary>
    public string Data { get; private set; } = "{}";

    public ApplicationStatus Status { get; private set; }
    public PaymentStatus PaymentStatus { get; private set; }
    public Guid? PaymentId { get; private set; }
    public decimal AmountDue { get; private set; }
    public string? WorkflowInstanceId { get; private set; }
    public string? LastNote { get; private set; }

    /// <summary>The reasons given with the latest status (e.g. rejection reasons picked from a list).</summary>
    public IReadOnlyList<StatusReason> LastReasons => _lastReasons;

    /// <summary>The process's own status under <see cref="Status"/> (its names for officers and applicants); null = the stage's standard name.</summary>
    public StatusLabel? StatusLabel { get; private set; }

    private readonly List<StatusReason> _lastReasons = [];

    /// <summary>
    /// While returned for correction: the form fields (top-level property names) the citizen must correct; only those may
    /// change on resubmission. Empty = the whole form.
    /// </summary>
    public IReadOnlyList<string> CorrectionFields => _correctionFields;

    private readonly List<string> _correctionFields = [];
    public DateTimeOffset SubmittedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    public IReadOnlyList<StatusChange> History => _history;
    public IReadOnlyList<DataRevision> Revisions => _revisions;
    public IReadOnlyList<SearchEntry> SearchEntries => _searchEntries;

    public bool IsClosed => Status is ApplicationStatus.Approved or ApplicationStatus.Rejected or ApplicationStatus.Cancelled;

    public ActionRequired? ActionRequired => ComputeActionRequired(Status, PaymentStatus, PaymentId, LastNote) is { } action
        && action.Type == RequiredAction.Correct
            ? action with { Reasons = _lastReasons, Fields = _correctionFields }
            : ComputeActionRequired(Status, PaymentStatus, PaymentId, LastNote);

    /// <summary>What the citizen must do next, if anything.</summary>
    public static ActionRequired? ComputeActionRequired(ApplicationStatus status, PaymentStatus paymentStatus, Guid? paymentId, string? lastNote) => status switch
    {
        ApplicationStatus.PendingPayment when paymentStatus == PaymentStatus.Pending && paymentId is not null => new ActionRequired(RequiredAction.Pay, null),
        ApplicationStatus.ReturnedForCorrection => new ActionRequired(RequiredAction.Correct, lastNote),
        _ => null,
    };

    /// <param name="validatedData">Data already validated against <see cref="ServiceSnapshot.FormSchemaJson"/> by the application layer.</param>
    public static Result<ServiceApplication> Submit(string referenceNumber, ServiceSnapshot service, Applicant applicant, string validatedData, DateTimeOffset now,
        OnBehalfOf? onBehalfOf = null, SubjectItem? subjectItem = null)
    {
        if (!service.IsActive)
        {
            return ApplicationErrors.ServiceInactive;
        }

        var application = new ServiceApplication
        {
            Id = Guid.CreateVersion7(),
            ReferenceNumber = referenceNumber,
            Service = service,
            Applicant = applicant,
            OnBehalfOf = onBehalfOf,
            SubjectItem = subjectItem,
            SubmittedAt = now,
            PaymentStatus = service.Fee > 0 ? PaymentStatus.Pending : PaymentStatus.NotRequired,
            AmountDue = service.Fee,
        };

        application.ReplaceData(validatedData, applicant.UserId, now);
        application.AddHistory(ApplicationStatus.Submitted, now, applicant.UserId, null);
        application.Raise(new ApplicationSubmittedDomainEvent(application.Id, now));
        return application;
    }

    /// <summary>
    /// Status change requested by the workflow, with the officer's reasons and, for a return for correction, the fields
    /// the citizen must correct.
    /// </summary>
    public Result SetStatus(ApplicationStatus status, string? note, string actorId, DateTimeOffset now,
        IReadOnlyList<StatusReason>? reasons = null, IReadOnlyList<string>? correctionFields = null, StatusLabel? label = null)
    {
        if (Status == status && LastNote == note && StatusLabel?.Code == label?.Code)
        {
            return Result.Success(); // idempotent
        }

        if (IsClosed)
        {
            return ApplicationErrors.InvalidTransition(Status, status);
        }

        if (status == ApplicationStatus.Submitted)
        {
            return ApplicationErrors.InvalidTransition(Status, status);
        }

        var previous = Status;
        LastNote = note;
        _lastReasons.Clear();
        _lastReasons.AddRange(reasons ?? []);
        _correctionFields.Clear();
        if (status == ApplicationStatus.ReturnedForCorrection)
        {
            _correctionFields.AddRange((correctionFields ?? []).Where(f => !string.IsNullOrWhiteSpace(f)).Distinct(StringComparer.Ordinal));
        }

        AddHistory(status, now, actorId, note, _lastReasons.Count > 0 ? [.. _lastReasons] : null, label);
        Raise(new ApplicationStatusChangedDomainEvent(Id, previous, status, note, now) { Reasons = _lastReasons.Count > 0 ? [.. _lastReasons] : null, Label = label });
        return Result.Success();
    }

    /// <summary>The citizen corrected the data after it was returned for correction.</summary>
    public Result Resubmit(string validatedData, DateTimeOffset now)
    {
        if (Status != ApplicationStatus.ReturnedForCorrection)
        {
            return Error.Conflict("Applications.NotReturned", "Only applications returned for correction can be resubmitted.");
        }

        if (_correctionFields.Count > 0 && ChangedOutsideScope(Data, validatedData, _correctionFields) is { Count: > 0 } outside)
        {
            var errors = new FieldErrors();
            foreach (var field in outside)
            {
                errors.Add(field, Message.Of("application.notReturned", "This part was not returned for correction, so it cannot change."));
            }

            return errors.ToError("Applications.OutsideCorrection", Message.Of("application.outsideCorrection", "Only the parts returned for correction can change."));
        }

        var previous = Status;
        ReplaceData(validatedData, Applicant.UserId, now);
        LastNote = null;
        _lastReasons.Clear();
        _correctionFields.Clear();
        AddHistory(ApplicationStatus.Submitted, now, Applicant.UserId, "Resubmitted");
        Raise(new ApplicationStatusChangedDomainEvent(Id, previous, ApplicationStatus.Submitted, "Resubmitted", now));
        Raise(new ApplicationResubmittedDomainEvent(Id, now));
        return Result.Success();
    }

    public Result Cancel(DateTimeOffset now)
    {
        if (IsClosed)
        {
            return ApplicationErrors.InvalidTransition(Status, ApplicationStatus.Cancelled);
        }

        var previous = Status;
        AddHistory(ApplicationStatus.Cancelled, now, Applicant.UserId, null);
        Raise(new ApplicationStatusChangedDomainEvent(Id, previous, ApplicationStatus.Cancelled, null, now));
        Raise(new ApplicationCancelledDomainEvent(Id, now));
        return Result.Success();
    }

    public void AttachWorkflow(string workflowInstanceId, DateTimeOffset now) => (WorkflowInstanceId, UpdatedAt) = (workflowInstanceId, now);

    public void AttachPayment(Guid paymentId, decimal amount, DateTimeOffset now)
    {
        if (PaymentStatus == PaymentStatus.Paid)
        {
            return;
        }

        PaymentId = paymentId;
        AmountDue = amount;
        PaymentStatus = PaymentStatus.Pending;
        UpdatedAt = now;
    }

    public void ConfirmPayment(Guid paymentId, DateTimeOffset paidAt)
    {
        PaymentId = paymentId;
        PaymentStatus = PaymentStatus.Paid;
        AmountDue = 0;
        UpdatedAt = paidAt;
    }

    public bool IsOwnedBy(string userId) => string.Equals(Applicant.UserId, userId, StringComparison.Ordinal);

    private void ReplaceData(string data, string by, DateTimeOffset now)
    {
        Data = data;
        _revisions.Add(new DataRevision(_revisions.Count + 1, data, now, by));
        _searchEntries.Clear();
        _searchEntries.AddRange(SearchIndex.Build(this));
        UpdatedAt = now;
    }

    private void AddHistory(ApplicationStatus status, DateTimeOffset at, string by, string? note, IReadOnlyList<StatusReason>? reasons = null, StatusLabel? label = null)
    {
        Status = status;
        StatusLabel = label; // a change without one (the applicant resubmitting, a payment) falls back to the stage's name
        UpdatedAt = at;
        _history.Add(new StatusChange(status, at, by, note) { Reasons = reasons, Label = label });
    }

    /// <summary>Top-level properties whose value differs between the two JSON objects, other than the allowed ones.</summary>
    public static IReadOnlyList<string> ChangedOutsideScope(string before, string after, IReadOnlyCollection<string> allowed)
    {
        var a = System.Text.Json.Nodes.JsonNode.Parse(before) as System.Text.Json.Nodes.JsonObject ?? [];
        var b = System.Text.Json.Nodes.JsonNode.Parse(after) as System.Text.Json.Nodes.JsonObject ?? [];
        return [.. a.Select(p => p.Key).Union(b.Select(p => p.Key)).Distinct(StringComparer.Ordinal)
            .Where(key => !allowed.Contains(key))
            .Where(key => !System.Text.Json.Nodes.JsonNode.DeepEquals(a[key], b[key]))
            .Order(StringComparer.Ordinal)];
    }
}

public enum ApplicationStatus
{
    Submitted,
    PendingPayment,
    UnderReview,
    ReturnedForCorrection,
    Approved,
    Rejected,
    Cancelled,
}

public enum PaymentStatus
{
    NotRequired,
    Pending,
    Paid,
}

public enum RequiredAction
{
    Pay,
    Correct,
}

public sealed record ActionRequired(RequiredAction Type, string? Note)
{
    public IReadOnlyList<StatusReason> Reasons { get; init; } = [];

    /// <summary>For a correction: the form fields to correct (empty = the whole form).</summary>
    public IReadOnlyList<string> Fields { get; init; } = [];
}

/// <summary>A reason given with a status (an item of a reference list): its code and label per language at the decision.</summary>
public sealed record StatusReason(string Code, LocalizedText Label);

/// <summary>A process's own status shown under the fixed stage: one name for officers, one for the applicant.</summary>
public sealed record StatusLabel(string Code, LocalizedText Internal, LocalizedText External);

public sealed record ApplicationSubmittedDomainEvent(Guid ApplicationId, DateTimeOffset OccurredAt) : DomainEvent(OccurredAt);

public sealed record ApplicationResubmittedDomainEvent(Guid ApplicationId, DateTimeOffset OccurredAt) : DomainEvent(OccurredAt);

public sealed record ApplicationCancelledDomainEvent(Guid ApplicationId, DateTimeOffset OccurredAt) : DomainEvent(OccurredAt);

public sealed record ApplicationStatusChangedDomainEvent(Guid ApplicationId, ApplicationStatus Previous, ApplicationStatus Current, string? Note, DateTimeOffset OccurredAt)
    : DomainEvent(OccurredAt)
{
    public IReadOnlyList<StatusReason>? Reasons { get; init; }

    public StatusLabel? Label { get; init; }
}

public static class ApplicationErrors
{
    public static readonly Error ServiceInactive = Error.Conflict("Applications.ServiceInactive", "This service is not currently accepting applications.");

    public static Error NotFound(Guid id) => Error.NotFound("Applications.NotFound", $"Application '{id}' was not found.");

    public static Error InvalidTransition(ApplicationStatus from, ApplicationStatus to) =>
        Error.Conflict("Applications.InvalidTransition", $"An application in status '{from}' cannot move to '{to}'.");
}
