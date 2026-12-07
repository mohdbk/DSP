using System.Text.Json;
using Dsp.Applications.Application.Abstractions;
using Dsp.Applications.Domain.Applications;
using Dsp.Platform.Domain.Localization;

namespace Dsp.Applications.Application.Applications;

public sealed record ActionRequiredDto(RequiredAction Type, string? Note)
{
    /// <summary>Reasons the officer gave (correction reasons), labels per language.</summary>
    public IReadOnlyList<ReasonDto> Reasons { get; init; } = [];

    /// <summary>The form fields to correct; empty = the whole form.</summary>
    public IReadOnlyList<string> Fields { get; init; } = [];
}

public sealed record ReasonDto(string Code, LocalizedText Label);

public sealed record ApplicationSummaryDto(
    Guid Id, string ReferenceNumber, Guid ServiceId, LocalizedText ServiceName, ApplicationStatus Status, PaymentStatus PaymentStatus,
    decimal? AmountDue, string Currency, ActionRequiredDto? ActionRequired, DateTimeOffset SubmittedAt, DateTimeOffset UpdatedAt)
{
    /// <summary>The organisation applied for, when not the citizen themselves.</summary>
    public LocalizedText? OnBehalfOf { get; init; }

    /// <summary>The process's own name for the status (the applicant's name here); null = the stage's standard name.</summary>
    public LocalizedText? StatusName { get; init; }
}

public sealed record OnBehalfOfDto(Guid OrganizationId, int Version, LocalizedText Name);

public sealed record SubjectItemDto(Guid ItemId, string Number, string TypeCode);

/// <param name="Rules">The terms the data must meet to be (re)submitted (the service's <c>application.rules</c>).</param>
public sealed record FormDto(JsonElement Schema, JsonElement UiSchema, JsonElement? Rules = null);

public sealed record HistoryDto(ApplicationStatus Status, DateTimeOffset At, string? Note, string? ChangedBy)
{
    public IReadOnlyList<ReasonDto> Reasons { get; init; } = [];

    /// <summary>The process's own name for the status: officers' name for staff, the applicant's otherwise.</summary>
    public LocalizedText? StatusName { get; init; }
}

public sealed record ApplicantDto(string UserId, LocalizedText Name, string? EmiratesId, string? Email);

public sealed record ApplicationDetailDto(
    Guid Id, string ReferenceNumber, Guid ServiceId, LocalizedText ServiceName, int ServiceVersion, ApplicationStatus Status,
    PaymentStatus PaymentStatus, Guid? PaymentId, decimal? AmountDue, string Currency, ActionRequiredDto? ActionRequired,
    JsonElement Data, FormDto Form, JsonElement DocumentGroups, DateTimeOffset SubmittedAt, DateTimeOffset UpdatedAt,
    IReadOnlyList<HistoryDto> History)
{
    public ApplicantDto? Applicant { get; init; }
    public OnBehalfOfDto? OnBehalfOf { get; init; }
    public SubjectItemDto? SubjectItem { get; init; }

    /// <summary>The process's own name for the status: officers' name for staff, the applicant's otherwise; null = the stage's name.</summary>
    public LocalizedText? StatusName { get; init; }

    /// <summary>Staff view: what the applicant sees for this status (when the process names it).</summary>
    public LocalizedText? ApplicantStatusName { get; init; }

    /// <summary>Citizen view: whether they may correct, pay or cancel (always for their own; per authorisation for an organisation's).</summary>
    public bool CanManage { get; init; } = true;

    /// <summary>Citizen view of an organisation's application: the representative who submitted it.</summary>
    public LocalizedText? SubmittedBy { get; init; }
    public string? WorkflowInstanceId { get; init; }
}

public sealed record SubmitApplicationResult(Guid Id, string ReferenceNumber, ApplicationStatus Status);

internal static class ApplicationMapping
{
    private static JsonElement Json(string json) => JsonDocument.Parse(json).RootElement.Clone();

    private static ActionRequiredDto? Action(ServiceApplication a) => a.ActionRequired is { } r
        ? new ActionRequiredDto(r.Type, r.Note) { Reasons = [.. r.Reasons.Select(Reason)], Fields = r.Fields }
        : null;

    private static ReasonDto Reason(StatusReason r) => new(r.Code, r.Label);

    public static ApplicationSummaryDto ToSummary(this ApplicationListItem a) => new(
        a.Id, a.ReferenceNumber, a.ServiceId, a.ServiceName, a.Status, a.PaymentStatus,
        a.AmountDue > 0 ? a.AmountDue : null, a.Currency,
        ServiceApplication.ComputeActionRequired(a.Status, a.PaymentStatus, a.PaymentId, a.LastNote) is { } r ? new ActionRequiredDto(r.Type, r.Note) : null,
        a.SubmittedAt, a.UpdatedAt) { OnBehalfOf = a.OrganizationName, StatusName = a.StatusLabel?.External };

    public static ApplicationDetailDto ToDetail(this ServiceApplication a, bool forStaff)
    {
        var detail = new ApplicationDetailDto(
            a.Id, a.ReferenceNumber, a.Service.ServiceId, a.Service.Name, a.Service.Version,
            a.Status, a.PaymentStatus, a.PaymentId, a.AmountDue > 0 ? a.AmountDue : null, a.Service.Currency, Action(a),
            Json(a.Data), new FormDto(Json(a.Service.FormSchemaJson), Json(a.Service.UiSchemaJson), Json(a.Service.RulesJson)), Json(a.Service.DocumentGroupsJson),
            a.SubmittedAt, a.UpdatedAt,
            [.. a.History.OrderBy(h => h.At).Select(h => new HistoryDto(h.Status, h.At, h.Note, forStaff ? h.ChangedBy : null)
            {
                Reasons = [.. (h.Reasons ?? []).Select(Reason)],
                StatusName = forStaff ? h.Label?.Internal : h.Label?.External,
            })])
        {
            StatusName = forStaff ? a.StatusLabel?.Internal : a.StatusLabel?.External,
            ApplicantStatusName = forStaff ? a.StatusLabel?.External : null,
            OnBehalfOf = a.OnBehalfOf is { } o ? new OnBehalfOfDto(o.OrganizationId, o.Version, o.Name) : null,
            SubjectItem = a.SubjectItem is { } i ? new SubjectItemDto(i.ItemId, i.Number, i.TypeCode) : null,
        };

        return forStaff
            ? detail with
            {
                Applicant = new ApplicantDto(a.Applicant.UserId, a.Applicant.Name, a.Applicant.EmiratesId, a.Applicant.Email),
                WorkflowInstanceId = a.WorkflowInstanceId,
            }
            : detail;
    }
}
