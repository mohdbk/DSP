using Dsp.Platform.Domain;
using Dsp.Platform.Domain.Localization;

namespace Dsp.Workflow.Domain.Processes;

/// <summary>
/// A process designed in the Service Studio, with its version history. <see cref="Entity{TId}.Id"/> is the process id
/// (kebab-case): services reference it and it is the engine definition id, so it never changes.
/// <para>
/// Drafts may be incomplete (the Studio saves work in progress); only a draft without validation errors can be published.
/// Publishing records the engine version the draft was deployed as; published versions are immutable.
/// </para>
/// </summary>
public sealed class WorkflowProcess : AggregateRoot<string>
{
    private readonly List<ProcessVersion> _versions = [];

    private WorkflowProcess() { } // EF Core

    /// <summary>False after deactivation: new applications cannot start it (running ones continue).</summary>
    public bool IsActive { get; private set; }
    public int? PublishedVersion { get; private set; }
    public DateTimeOffset? PublishedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public string UpdatedBy { get; private set; } = null!;

    // Projection of the published version (or of the first draft until something is published), for listing.
    public LocalizedText Name { get; private set; } = null!;
    public LocalizedText? Description { get; private set; }

    public IReadOnlyList<ProcessVersion> Versions => _versions;
    public ProcessVersion? Draft => _versions.SingleOrDefault(v => v.State == ProcessVersionState.Draft);
    public ProcessVersion? Published => _versions.SingleOrDefault(v => v.State == ProcessVersionState.Published);

    public static Result<WorkflowProcess> Create(ProcessDefinition definition, string actor, DateTimeOffset now)
    {
        if (ProcessValidator.Validate(definition, []).Issues.FirstOrDefault(i => i.Code is "id-invalid" or "id-reserved") is { } idIssue)
        {
            return ProcessErrors.InvalidId(idIssue.Message);
        }

        var process = new WorkflowProcess { Id = definition.Id, IsActive = true };
        process._versions.Add(ProcessVersion.NewDraft(process.Id, 1, definition, actor, now));
        process.Project(definition);
        process.Touch(actor, now);
        return process;
    }

    /// <summary>Creates the next draft, or replaces the content of the existing one.</summary>
    public Result SaveDraft(ProcessDefinition definition, string actor, DateTimeOffset now)
    {
        if (definition.Id != Id)
        {
            return ProcessErrors.IdImmutable(Id);
        }

        if (Draft is { } draft)
        {
            draft.Replace(definition, actor, now);
        }
        else
        {
            _versions.Add(ProcessVersion.NewDraft(Id, _versions.Max(v => v.Version) + 1, definition, actor, now));
        }

        if (PublishedVersion is null)
        {
            Project(definition);
        }

        Touch(actor, now);
        return Result.Success();
    }

    /// <summary>
    /// Copies an earlier version into the draft (creating one if needed) so it can be reviewed and published again.
    /// History is never rewritten: the restored content becomes a new version when published.
    /// </summary>
    public Result RestoreVersion(int version, string actor, DateTimeOffset now)
    {
        if (_versions.SingleOrDefault(v => v.Version == version) is not { } source)
        {
            return ProcessErrors.VersionNotFound(version);
        }

        if (source.State == ProcessVersionState.Draft)
        {
            return Error.Conflict("Processes.AlreadyDraft", $"Version {version} is the current draft.");
        }

        return SaveDraft(source.Definition, actor, now);
    }

    public Result DiscardDraft(string actor, DateTimeOffset now)
    {
        if (Draft is not { } draft)
        {
            return ProcessErrors.NoDraft;
        }

        if (PublishedVersion is null)
        {
            return Error.Conflict("Processes.CannotDiscardOnlyVersion", "The first draft of an unpublished process cannot be discarded.");
        }

        _versions.Remove(draft);
        Touch(actor, now);
        return Result.Success();
    }

    /// <summary>
    /// Checks that the draft can be published (exists and has no validation errors). Called before deploying it to the
    /// engine, so nothing is deployed for a draft that would be refused.
    /// </summary>
    /// <param name="references">Checks of what the draft refers to outside itself (e.g. connections), made by the caller.</param>
    public Result<ProcessVersion> PrepareToPublish(IReadOnlyCollection<string> requiredLanguages, Func<ProcessDefinition, IReadOnlyList<ProcessIssue>>? references = null)
    {
        if (Draft is not { } draft)
        {
            return ProcessErrors.NoDraft;
        }

        var validation = ProcessValidator.Validate(draft.Definition, requiredLanguages);
        if (references?.Invoke(draft.Definition) is { Count: > 0 } outside)
        {
            validation = new ProcessValidationResult([.. validation.Issues, .. outside]);
        }

        return validation.IsValid ? draft : ProcessErrors.Invalid(validation);
    }

    /// <summary>Marks the draft published as <paramref name="engineVersion"/>; the previous published version is retired.</summary>
    public Result Publish(int engineVersion, string actor, DateTimeOffset now)
    {
        if (Draft is not { } draft)
        {
            return ProcessErrors.NoDraft;
        }

        Published?.Retire();
        draft.Publish(engineVersion, actor, now);
        PublishedVersion = draft.Version;
        PublishedAt = now;
        IsActive = true;
        Project(draft.Definition);
        Touch(actor, now);
        Raise(new ProcessPublishedDomainEvent(Id, draft.Version, engineVersion, now));
        return Result.Success();
    }

    public Result Deactivate(string actor, DateTimeOffset now)
    {
        if (!IsActive)
        {
            return Result.Success();
        }

        IsActive = false;
        Touch(actor, now);
        Raise(new ProcessDeactivatedDomainEvent(Id, now));
        return Result.Success();
    }

    /// <summary>Re-enables the published version; the caller redeploys it to the engine and records the new engine version.</summary>
    public Result Activate(int engineVersion, string actor, DateTimeOffset now)
    {
        if (Published is not { } published)
        {
            return ProcessErrors.NotPublished;
        }

        published.Redeployed(engineVersion);
        IsActive = true;
        Touch(actor, now);
        Raise(new ProcessPublishedDomainEvent(Id, published.Version, engineVersion, now));
        return Result.Success();
    }

    private void Project(ProcessDefinition definition)
    {
        Name = definition.Name ?? LocalizedText.Empty;
        Description = definition.Description;
    }

    private void Touch(string actor, DateTimeOffset now) => (UpdatedAt, UpdatedBy) = (now, actor);
}

public enum ProcessVersionState
{
    Draft,
    Published,
    Retired,
}

/// <summary>One revision of a process (mutable only while it is a draft).</summary>
public sealed class ProcessVersion
{
    private ProcessVersion() { } // EF Core

    public string ProcessId { get; private set; } = null!;
    public int Version { get; private set; }
    public ProcessVersionState State { get; private set; }
    public ProcessDefinition Definition { get; private set; } = null!;
    public DateTimeOffset CreatedAt { get; private set; }
    public string CreatedBy { get; private set; } = null!;
    public DateTimeOffset? PublishedAt { get; private set; }
    public string? PublishedBy { get; private set; }

    /// <summary>The engine (Elsa) version this revision was last deployed as.</summary>
    public int? EngineVersion { get; private set; }

    internal static ProcessVersion NewDraft(string processId, int version, ProcessDefinition definition, string actor, DateTimeOffset now) => new()
    {
        ProcessId = processId,
        Version = version,
        State = ProcessVersionState.Draft,
        Definition = definition,
        CreatedAt = now,
        CreatedBy = actor,
    };

    internal void Replace(ProcessDefinition definition, string actor, DateTimeOffset now) =>
        (Definition, CreatedAt, CreatedBy) = (definition, now, actor);

    internal void Publish(int engineVersion, string actor, DateTimeOffset now) =>
        (State, EngineVersion, PublishedAt, PublishedBy) = (ProcessVersionState.Published, engineVersion, now, actor);

    internal void Redeployed(int engineVersion) => EngineVersion = engineVersion;

    internal void Retire() => State = ProcessVersionState.Retired;
}

public sealed record ProcessPublishedDomainEvent(string ProcessId, int Version, int EngineVersion, DateTimeOffset OccurredAt) : DomainEvent(OccurredAt);

public sealed record ProcessDeactivatedDomainEvent(string ProcessId, DateTimeOffset OccurredAt) : DomainEvent(OccurredAt);

public static class ProcessErrors
{
    public static readonly Error NoDraft = Error.Conflict("Processes.NoDraft", "There is no draft to publish or discard.");

    public static readonly Error NotPublished = Error.Conflict("Processes.NotPublished", "Only a published process can be activated.");

    public static Error NotFound(string id) => Error.NotFound("Processes.NotFound", $"Process '{id}' was not found.");

    public static Error VersionNotFound(int version) => Error.NotFound("Processes.VersionNotFound", $"Version {version} was not found.");

    public static Error Duplicate(string id) => Error.Conflict("Processes.Duplicate", $"A process with id '{id}' already exists.");

    public static Error InvalidId(string message) => Error.Validation("Processes.InvalidId", message,
        new Dictionary<string, string[]> { ["id"] = [message] });

    public static Error IdImmutable(string id) => Error.Validation("Processes.IdImmutable", $"The process id cannot change (it is '{id}').",
        new Dictionary<string, string[]> { ["id"] = ["The process id cannot change."] });

    /// <summary>Validation errors keyed "steps.&lt;stepId&gt;.&lt;field&gt;" (or the process field) for the Studio to place them.</summary>
    public static Error Invalid(ProcessValidationResult validation) => Error.Validation(
        "Processes.Invalid",
        "The process has errors and cannot be published.",
        validation.Errors
            .GroupBy(e => e.StepId is null ? e.Field ?? "process" : $"steps.{e.StepId}" + (e.Field is null ? string.Empty : "." + e.Field))
            .ToDictionary(g => g.Key, g => g.Select(e => e.Message).ToArray()));
}
