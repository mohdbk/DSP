using Dsp.Platform.Domain.Conditions;
using Dsp.Platform.Application.Lists;
using System.Text.Json;
using Dsp.Contracts.Workflow;
using Dsp.Platform.Application.Abstractions;
using Dsp.Platform.Application.Messaging;
using Dsp.Platform.Domain;
using Dsp.Platform.Domain.Localization;
using Dsp.Workflow.Application.Abstractions;
using Dsp.Workflow.Domain.Processes;

namespace Dsp.Workflow.Application.Processes;

internal static class ProcessParsing
{
    /// <summary>Reads the process JSON; shape errors (unknown step type, missing property, bad JSON) become a validation error.</summary>
    public static Result<ProcessDefinition> Parse(JsonElement raw)
    {
        try
        {
            return ProcessJson.Deserialize(raw.GetRawText());
        }
        catch (JsonException ex)
        {
            var message = $"The process is not in the expected format: {ex.Message}";
            return Error.Validation("Processes.Malformed", message, new Dictionary<string, string[]> { [ex.Path ?? "process"] = [message] });
        }
    }

    /// <summary>Engine failures (e.g. the id belongs to a definition the Studio does not own) surface as conflicts, not 500s.</summary>
    public static async Task<Result<ProcessDeployment>> DeployAsync(IProcessDeployer deployer, ProcessDefinition definition, CancellationToken cancellationToken)
    {
        try
        {
            return await deployer.DeployAsync(definition, cancellationToken);
        }
        catch (InvalidOperationException ex)
        {
            return Error.Conflict("Processes.DeployFailed", ex.Message);
        }
    }
}

// ---------- Queries ----------

public sealed record ListProcessesQuery(ListRequest List) : IQuery<ListPage<ProcessSummaryDto>>;

internal sealed class ListProcessesHandler(IProcessRepository processes, LanguageSettings languages, IListExecutor lists)
    : IQueryHandler<ListProcessesQuery, ListPage<ProcessSummaryDto>>
{
    public async Task<Result<ListPage<ProcessSummaryDto>>> Handle(ListProcessesQuery query, CancellationToken cancellationToken)
    {
        var spec = new ListSpec<ProcessSummaryDto>()
            .Search((q, text) => q.Where(p => p.Id.Contains(text, StringComparison.OrdinalIgnoreCase)
                || p.Name.Values.Values.Any(v => v.Contains(text, StringComparison.OrdinalIgnoreCase))))
            .Sort("name", p => p.Name.Get(RequestLanguage.Current, languages.Fallbacks))
            .Sort("id", p => p.Id)
            .Sort("updatedAt", p => p.UpdatedAt)
            .DefaultSort("name")
            .FilterBool("isActive", p => p.IsActive)
            .FilterBool("hasDraft", p => p.DraftVersion != null)
            .FilterBool("published", p => p.PublishedVersion != null)
            .Facet("isActive", p => p.IsActive);
        return await lists.ExecuteAsync((await processes.ListAsync(cancellationToken)).Select(p => p.ToSummary()).AsQueryable(), spec, query.List, cancellationToken);
    }
}

/// <summary>What a process refers to (published version and draft): connections and certificate layouts.</summary>
public sealed record ProcessUsageDto(string ProcessId, LocalizedText Name, bool IsActive, bool HasDraft, IReadOnlyList<string> Connectors, IReadOnlyList<string> CertificateTemplates);

/// <summary>Process references as a list: filter f.connector=x or f.certificateTemplate=y before changing x or y.</summary>
public sealed record ListProcessUsagesQuery(ListRequest List) : IQuery<ListPage<ProcessUsageDto>>;

internal sealed class ListProcessUsagesHandler(IProcessRepository processes, IListExecutor lists) : IQueryHandler<ListProcessUsagesQuery, ListPage<ProcessUsageDto>>
{
    private static readonly ListSpec<ProcessUsageDto> Spec = new ListSpec<ProcessUsageDto>()
        .Search((q, text) => q.Where(p => p.ProcessId.Contains(text, StringComparison.OrdinalIgnoreCase) || p.Name.Values.Values.Any(v => v.Contains(text, StringComparison.OrdinalIgnoreCase))))
        .Sort("processId", p => p.ProcessId)
        .DefaultSort("processId")
        .Filter("connector", (q, values) => q.Where(p => p.Connectors.Any(c => values.Contains(c))))
        .Filter("certificateTemplate", (q, values) => q.Where(p => p.CertificateTemplates.Any(c => values.Contains(c))))
        .FilterBool("isActive", p => p.IsActive);

    public async Task<Result<ListPage<ProcessUsageDto>>> Handle(ListProcessUsagesQuery query, CancellationToken cancellationToken)
    {
        var rows = (await processes.ListAsync(cancellationToken)).Select(p =>
        {
            var steps = p.Versions.Where(v => v.State == ProcessVersionState.Draft || v.Version == p.PublishedVersion).SelectMany(v => v.Definition.Steps).ToList();
            return new ProcessUsageDto(p.Id, p.Name, p.IsActive, p.Draft is not null,
                [.. steps.OfType<RestStep>().Select(r => r.Connector).Distinct()],
                [.. steps.OfType<CertificateStep>().Select(c => c.Template).Distinct()]);
        }).ToList();
        return await lists.ExecuteAsync(rows.AsQueryable(), Spec, query.List, cancellationToken);
    }
}

public sealed record GetProcessQuery(string Id) : IQuery<ProcessDto>;

internal sealed class GetProcessHandler(IProcessRepository processes, LanguageSettings languages) : IQueryHandler<GetProcessQuery, ProcessDto>
{
    public async Task<Result<ProcessDto>> Handle(GetProcessQuery query, CancellationToken cancellationToken) =>
        await processes.GetAsync(query.Id, cancellationToken) is { } p ? p.ToDto(languages.RequiredCodes) : ProcessErrors.NotFound(query.Id);
}

public sealed record GetProcessVersionQuery(string Id, int Version) : IQuery<ProcessVersionDto>;

internal sealed class GetProcessVersionHandler(IProcessRepository processes) : IQueryHandler<GetProcessVersionQuery, ProcessVersionDto>
{
    public async Task<Result<ProcessVersionDto>> Handle(GetProcessVersionQuery query, CancellationToken cancellationToken)
    {
        if (await processes.GetAsync(query.Id, cancellationToken) is not { } process)
        {
            return ProcessErrors.NotFound(query.Id);
        }

        return process.Versions.SingleOrDefault(v => v.Version == query.Version) is { } version
            ? version.ToDto(includeDefinition: true)
            : ProcessErrors.VersionNotFound(query.Version);
    }
}

/// <summary>Validates a process without saving it (the Studio calls this as the analyst edits).</summary>
public sealed record ValidateProcessQuery(JsonElement Definition) : IQuery<ProcessValidationResult>;

internal sealed class ValidateProcessHandler(LanguageSettings languages, IRestConnectorRepository connectors) : IQueryHandler<ValidateProcessQuery, ProcessValidationResult>
{
    public async Task<Result<ProcessValidationResult>> Handle(ValidateProcessQuery query, CancellationToken cancellationToken)
    {
        var parsed = ProcessParsing.Parse(query.Definition);
        if (parsed.IsFailure)
        {
            return parsed.Error;
        }

        var validation = ProcessValidator.Validate(parsed.Value, languages.RequiredCodes);
        var references = await ProcessReferences.CheckAsync(parsed.Value, connectors, cancellationToken);
        return references.Count == 0 ? validation : new ProcessValidationResult([.. validation.Issues, .. references]);
    }
}

public sealed record GetProcessDesignerMetadataQuery : IQuery<ProcessDesignerMetadataDto>;

internal sealed class GetProcessDesignerMetadataHandler(LanguageSettings languages) : IQueryHandler<GetProcessDesignerMetadataQuery, ProcessDesignerMetadataDto>
{
    // From the format's own type discriminators, so a new step type can never be missing here.
    private static readonly string[] StepTypes = [.. System.Reflection.CustomAttributeExtensions
        .GetCustomAttributes<System.Text.Json.Serialization.JsonDerivedTypeAttribute>(typeof(ProcessStep))
        .Select(a => (string)a.TypeDiscriminator!)];

    public Task<Result<ProcessDesignerMetadataDto>> Handle(GetProcessDesignerMetadataQuery query, CancellationToken cancellationToken)
    {
        var facts = ProcessFacts.All.Select(f => new ProcessFactDto(
            f.Code,
            f.Kind,
            f.Name,
            [.. Enum.GetValues<ConditionOperator>().Where(op => ProcessFacts.IsAllowed(f.Kind, op)).Select(op => JsonNamingPolicy.CamelCase.ConvertName(op.ToString()))]));

        Result<ProcessDesignerMetadataDto> result = new ProcessDesignerMetadataDto(
            ProcessDefinition.CurrentFormat,
            StepTypes,
            ProcessStatuses.Settable,
            ProcessStatuses.Final,
            [.. facts],
            ProcessValidator.OutcomeStyles,
            languages.RequiredCodes,
            ProcessValidator.MaxSteps,
            ProcessValidator.MaxOutcomes);
        return Task.FromResult(result);
    }
}

// ---------- Commands ----------

public sealed record CreateProcessCommand(JsonElement Definition) : ICommand<ProcessDto>;

internal sealed class CreateProcessHandler(IProcessRepository processes, ICurrentUser user, IUnitOfWork uow, TimeProvider clock, LanguageSettings languages)
    : ICommandHandler<CreateProcessCommand, ProcessDto>
{
    public async Task<Result<ProcessDto>> Handle(CreateProcessCommand command, CancellationToken cancellationToken)
    {
        var parsed = ProcessParsing.Parse(command.Definition);
        if (parsed.IsFailure)
        {
            return parsed.Error;
        }

        if (await processes.ExistsAsync(parsed.Value.Id, cancellationToken))
        {
            return ProcessErrors.Duplicate(parsed.Value.Id);
        }

        var created = WorkflowProcess.Create(parsed.Value, user.UserId, clock.GetUtcNow());
        if (created.IsFailure)
        {
            return created.Error;
        }

        processes.Add(created.Value);
        await uow.SaveChangesAsync(cancellationToken);
        return created.Value.ToDto(languages.RequiredCodes);
    }
}

public sealed record SaveProcessDraftCommand(string Id, JsonElement Definition) : ICommand<ProcessDto>;

internal sealed class SaveProcessDraftHandler(IProcessRepository processes, ICurrentUser user, IUnitOfWork uow, TimeProvider clock, LanguageSettings languages)
    : ICommandHandler<SaveProcessDraftCommand, ProcessDto>
{
    public async Task<Result<ProcessDto>> Handle(SaveProcessDraftCommand command, CancellationToken cancellationToken)
    {
        if (await processes.GetAsync(command.Id, cancellationToken) is not { } process)
        {
            return ProcessErrors.NotFound(command.Id);
        }

        var parsed = ProcessParsing.Parse(command.Definition);
        if (parsed.IsFailure)
        {
            return parsed.Error;
        }

        var saved = process.SaveDraft(parsed.Value, user.UserId, clock.GetUtcNow());
        if (saved.IsFailure)
        {
            return saved.Error;
        }

        await uow.SaveChangesAsync(cancellationToken);
        return process.ToDto(languages.RequiredCodes);
    }
}

public sealed record RestoreProcessVersionCommand(string Id, int Version) : ICommand<ProcessDto>;

internal sealed class RestoreProcessVersionHandler(IProcessRepository processes, ICurrentUser user, IUnitOfWork uow, TimeProvider clock, LanguageSettings languages)
    : ICommandHandler<RestoreProcessVersionCommand, ProcessDto>
{
    public async Task<Result<ProcessDto>> Handle(RestoreProcessVersionCommand command, CancellationToken cancellationToken)
    {
        if (await processes.GetAsync(command.Id, cancellationToken) is not { } process)
        {
            return ProcessErrors.NotFound(command.Id);
        }

        var restored = process.RestoreVersion(command.Version, user.UserId, clock.GetUtcNow());
        if (restored.IsFailure)
        {
            return restored.Error;
        }

        await uow.SaveChangesAsync(cancellationToken);
        return process.ToDto(languages.RequiredCodes);
    }
}

public enum ProcessAction
{
    DiscardDraft,
    Publish,
    Activate,
    Deactivate,
}

public sealed record ProcessActionCommand(string Id, ProcessAction Action) : ICommand<ProcessDto>;

/// <summary>
/// Publish / activate deploy to the engine first and record the result second: if deploying fails nothing changes; if
/// saving fails after a deploy, the engine holds an extra (identical) version and retrying is safe.
/// </summary>
internal sealed class ProcessActionHandler(
    IProcessRepository processes,
    IProcessDeployer deployer,
    ICurrentUser user,
    IUnitOfWork uow,
    TimeProvider clock,
    LanguageSettings languages,
    IRestConnectorRepository connectors) : ICommandHandler<ProcessActionCommand, ProcessDto>
{
    public async Task<Result<ProcessDto>> Handle(ProcessActionCommand command, CancellationToken cancellationToken)
    {
        if (await processes.GetAsync(command.Id, cancellationToken) is not { } process)
        {
            return ProcessErrors.NotFound(command.Id);
        }

        var now = clock.GetUtcNow();
        var result = command.Action switch
        {
            ProcessAction.DiscardDraft => process.DiscardDraft(user.UserId, now),
            ProcessAction.Publish => await PublishAsync(process, now, cancellationToken),
            ProcessAction.Activate => await ActivateAsync(process, now, cancellationToken),
            ProcessAction.Deactivate => await DeactivateAsync(process, now, cancellationToken),
            _ => throw new ArgumentOutOfRangeException(nameof(command)),
        };

        if (result.IsFailure)
        {
            return result.Error;
        }

        await uow.SaveChangesAsync(cancellationToken);
        return process.ToDto(languages.RequiredCodes);
    }

    private async Task<Result> PublishAsync(WorkflowProcess process, DateTimeOffset now, CancellationToken cancellationToken)
    {
        // Connections must exist and be on: otherwise the first application would fail at that step.
        var references = process.Draft is { } pending ? await ProcessReferences.CheckAsync(pending.Definition, connectors, cancellationToken) : [];
        var draft = process.PrepareToPublish(languages.RequiredCodes, _ => references);
        if (draft.IsFailure)
        {
            return draft.Error;
        }

        var deployment = await ProcessParsing.DeployAsync(deployer, draft.Value.Definition, cancellationToken);
        return deployment.IsFailure ? deployment.Error : process.Publish(deployment.Value.EngineVersion, user.UserId, now);
    }

    private async Task<Result> ActivateAsync(WorkflowProcess process, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (process.Published is not { } published)
        {
            return ProcessErrors.NotPublished;
        }

        var deployment = await ProcessParsing.DeployAsync(deployer, published.Definition, cancellationToken);
        return deployment.IsFailure ? deployment.Error : process.Activate(deployment.Value.EngineVersion, user.UserId, now);
    }

    private async Task<Result> DeactivateAsync(WorkflowProcess process, DateTimeOffset now, CancellationToken cancellationToken)
    {
        await deployer.RetractAsync(process.Id, cancellationToken);
        return process.Deactivate(user.UserId, now);
    }
}

// ---------- Integration events ----------

internal sealed class PublishProcessPublished(IProcessRepository processes, IEventBus bus) : IDomainEventHandler<ProcessPublishedDomainEvent>
{
    public async Task Handle(ProcessPublishedDomainEvent e, CancellationToken cancellationToken)
    {
        var process = (await processes.GetAsync(e.ProcessId, cancellationToken))!;
        await bus.PublishAsync(new ProcessPublished(e.ProcessId, e.Version, process.Name.Values, e.OccurredAt), cancellationToken);
    }
}

internal sealed class PublishProcessDeactivated(IEventBus bus) : IDomainEventHandler<ProcessDeactivatedDomainEvent>
{
    public Task Handle(ProcessDeactivatedDomainEvent e, CancellationToken cancellationToken) =>
        bus.PublishAsync(new ProcessDeactivated(e.ProcessId, e.OccurredAt), cancellationToken);
}
