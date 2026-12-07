using System.Text.Json;
using Dsp.Platform.Domain.Localization;
using Dsp.Workflow.Domain.Processes;

namespace Dsp.Workflow.Application.Processes;

public sealed record ProcessSummaryDto(
    string Id,
    LocalizedText Name,
    LocalizedText? Description,
    bool IsActive,
    int? PublishedVersion,
    DateTimeOffset? PublishedAt,
    int? DraftVersion,
    DateTimeOffset UpdatedAt,
    string UpdatedBy);

public sealed record ProcessVersionDto(
    int Version,
    ProcessVersionState State,
    int? EngineVersion,
    DateTimeOffset CreatedAt,
    string CreatedBy,
    DateTimeOffset? PublishedAt,
    string? PublishedBy,
    JsonElement? Definition);

/// <summary>
/// A process for the Studio: version history, the draft and published definitions (in the process JSON format) and the
/// draft's validation issues, so the Studio can show what blocks publishing.
/// </summary>
public sealed record ProcessDto(
    ProcessSummaryDto Summary,
    IReadOnlyList<ProcessVersionDto> Versions,
    JsonElement? Draft,
    JsonElement? Published,
    IReadOnlyList<ProcessIssue> DraftIssues);

/// <summary>What the Studio needs to build its palette and forms; everything comes from the server's rules.</summary>
public sealed record ProcessDesignerMetadataDto(
    int Format,
    IReadOnlyList<string> StepTypes,
    IReadOnlyList<string> Statuses,
    IReadOnlyList<string> FinalStatuses,
    IReadOnlyList<ProcessFactDto> Facts,
    IReadOnlyList<string> OutcomeStyles,
    IReadOnlyList<string> RequiredLanguages,
    int MaxSteps,
    int MaxOutcomes);

public sealed record ProcessFactDto(string Code, FactKind Kind, LocalizedText Name, IReadOnlyList<string> Operators);

internal static class ProcessMapping
{
    public static ProcessSummaryDto ToSummary(this WorkflowProcess p) =>
        new(p.Id, p.Name, p.Description, p.IsActive, p.PublishedVersion, p.PublishedAt, p.Draft?.Version, p.UpdatedAt, p.UpdatedBy);

    public static ProcessDto ToDto(this WorkflowProcess p, IReadOnlyCollection<string> requiredLanguages) => new(
        p.ToSummary(),
        [.. p.Versions.OrderByDescending(v => v.Version).Select(v => v.ToDto(includeDefinition: false))],
        p.Draft is { } d ? ToJson(d.Definition) : null,
        p.Published is { } pub ? ToJson(pub.Definition) : null,
        p.Draft is { } draft ? ProcessValidator.Validate(draft.Definition, requiredLanguages).Issues : []);

    public static ProcessVersionDto ToDto(this ProcessVersion v, bool includeDefinition) =>
        new(v.Version, v.State, v.EngineVersion, v.CreatedAt, v.CreatedBy, v.PublishedAt, v.PublishedBy,
            includeDefinition ? ToJson(v.Definition) : null);

    public static JsonElement ToJson(ProcessDefinition definition) =>
        JsonSerializer.SerializeToElement(definition, ProcessJson.Options);
}
