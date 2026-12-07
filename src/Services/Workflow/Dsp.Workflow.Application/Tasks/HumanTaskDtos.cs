using Dsp.Platform.Domain.Localization;
using Dsp.Workflow.Domain.Tasks;

namespace Dsp.Workflow.Application.Tasks;

// LocalizedText serialises as a { "<language>": "<text>" } map.

public sealed record TaskOutcomeDto(string Code, LocalizedText Label, bool RequiresNote, string Style)
{
    /// <summary>Reference list the officer picks reasons from (e.g. "rejection-reasons").</summary>
    public string? ReasonList { get; init; }

    public bool ReasonsRequired { get; init; }

    /// <summary>The officer chooses which parts of the form the citizen must correct.</summary>
    public bool SelectFields { get; init; }
}

public sealed record TaskReasonDto(string Code, LocalizedText Label);

public sealed record HumanTaskDto(
    Guid Id,
    LocalizedText Title,
    LocalizedText? Instructions,
    Guid ApplicationId,
    string ReferenceNumber,
    LocalizedText ServiceName,
    string Queue,
    HumanTaskStatus Status,
    string? AssigneeId,
    LocalizedText? AssigneeName,
    IReadOnlyList<TaskOutcomeDto> Outcomes,
    string? Outcome,
    string? Note,
    DateTimeOffset CreatedAt,
    DateTimeOffset? DueAt,
    DateTimeOffset? CompletedAt,
    DateTimeOffset? WarnAt,
    SlaState SlaState,
    DateTimeOffset? EscalatedAt,
    string? EscalatedFrom)
{
    public string? StepId { get; init; }

    public string? ServiceCode { get; init; }

    public LocalizedText? ApplicantName { get; init; }

    /// <summary>Audit trail: created, claimed, released, assigned (by whom, to whom, why), escalated, completed…</summary>
    public IReadOnlyList<TaskEventDto> History { get; init; } = [];

    /// <summary>The reasons given with the decision.</summary>
    public IReadOnlyList<TaskReasonDto> Reasons { get; init; } = [];

    /// <summary>The form fields returned for correction with the decision.</summary>
    public IReadOnlyList<string> CorrectionFields { get; init; } = [];
}

public sealed record TaskEventDto(string Action, DateTimeOffset At, string? By, string? To, string? Note);

public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount);

internal static class HumanTaskMapping
{
    public static HumanTaskDto ToDto(this HumanTask t, DateTimeOffset? now = null) => new(
        t.Id,
        t.Title,
        t.Instructions,
        t.ApplicationId,
        t.ReferenceNumber,
        t.ServiceName,
        t.Queue,
        t.Status,
        t.AssigneeId,
        t.AssigneeName,
        [.. t.Outcomes.Select(o => new TaskOutcomeDto(o.Code, o.Label, o.RequiresNote, o.Style)
            { ReasonList = o.ReasonList, ReasonsRequired = o.ReasonsRequired, SelectFields = o.SelectFields })],
        t.Outcome,
        t.Note,
        t.CreatedAt,
        t.DueAt,
        t.CompletedAt,
        t.WarnAt,
        t.SlaStateAt(now ?? DateTimeOffset.UtcNow),
        t.EscalatedAt,
        t.EscalatedFrom)
    {
        ServiceCode = t.ServiceCode,
        ApplicantName = t.ApplicantName,
        StepId = t.StepId,
        Reasons = [.. t.Reasons.Select(r => new TaskReasonDto(r.Code, r.Label))],
        CorrectionFields = t.CorrectionFields,
        History = [.. t.History.OrderBy(e => e.Sequence).ThenBy(e => e.At).Select(e => new TaskEventDto(e.Action, e.At, e.By, e.To, e.Note))],
    };
}
