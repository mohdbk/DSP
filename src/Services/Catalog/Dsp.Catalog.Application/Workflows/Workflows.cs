using Dsp.Platform.Application.Lists;
using Dsp.Catalog.Application.Abstractions;
using Dsp.Catalog.Domain.Services;
using Dsp.Catalog.Domain.Workflows;
using Dsp.Contracts.Workflow;
using Dsp.Platform.Application.Abstractions;
using Dsp.Platform.Application.Messaging;
using Dsp.Platform.Domain;
using Dsp.Platform.Domain.Localization;

namespace Dsp.Catalog.Application.Workflows;

/// <summary>A workflow a service can run: a platform (code-first) workflow or a published Service Studio process.</summary>
public sealed record WorkflowOptionDto(string Id, LocalizedText Name, LocalizedText? Description, WorkflowKind Kind, bool IsActive, int? PublishedVersion);

public enum WorkflowKind
{
    Platform,
    Process,
}

/// <summary>Decides whether a service may be published with the workflow its document names.</summary>
internal sealed class WorkflowAvailability(IKnownProcessRepository processes)
{
    public async Task<Result> CheckAsync(ServiceDocument document, CancellationToken cancellationToken)
    {
        var header = document.Header;
        if (header.ApplicationMode == ApplicationMode.External
            || string.IsNullOrWhiteSpace(header.WorkflowDefinitionId)   // platform default
            || PlatformWorkflows.IsPlatform(header.WorkflowDefinitionId))
        {
            return Result.Success();
        }

        var process = await processes.GetAsync(header.WorkflowDefinitionId, cancellationToken);
        return process is { IsActive: true }
            ? Result.Success()
            : WorkflowErrors.Unavailable(header.WorkflowDefinitionId, known: process is not null);
    }
}

// ---------- Queries ----------

public sealed record ListWorkflowOptionsQuery(ListRequest List) : IQuery<ListPage<WorkflowOptionDto>>;

internal sealed class ListWorkflowOptionsHandler(IKnownProcessRepository processes, LanguageSettings languages, IListExecutor lists)
    : IQueryHandler<ListWorkflowOptionsQuery, ListPage<WorkflowOptionDto>>
{
    public async Task<Result<ListPage<WorkflowOptionDto>>> Handle(ListWorkflowOptionsQuery query, CancellationToken cancellationToken)
    {
        var lang = Dsp.Catalog.Application.Services.ServiceLists.Language(languages);
        var spec = new ListSpec<WorkflowOptionDto>()
            .Search((q, text) => q.Where(w => w.Id.Contains(text, StringComparison.OrdinalIgnoreCase) || w.Name.Values.Values.Any(v => v.Contains(text, StringComparison.OrdinalIgnoreCase))))
            .Sort("name", w => w.Name.Get(lang, languages.Fallbacks))
            .Sort("active", w => w.IsActive ? 0 : 1)
            .DefaultSort("active", "name")
            .FilterBool("isActive", w => w.IsActive)
            .FilterEnum("kind", (WorkflowOptionDto w) => w.Kind)
            .FilterIn("id", w => w.Id);
        var platform = PlatformWorkflows.All.Select(w =>
            new WorkflowOptionDto(w.Id, LocalizedText.From(w.Name), LocalizedText.From(w.Description), WorkflowKind.Platform, true, null));
        var studio = (await processes.ListAsync(cancellationToken))
            .Where(p => p.PublishedVersion > 0) // tombstones
            .Select(p => new WorkflowOptionDto(p.Id, p.Name, null, WorkflowKind.Process, p.IsActive, p.PublishedVersion));
        return await lists.ExecuteAsync(platform.Concat(studio).ToList().AsQueryable(), spec, query.List, cancellationToken);
    }
}

// ---------- Commands (from Workflow service events) ----------

public sealed record ApplyProcessPublishedCommand(string ProcessId, IReadOnlyDictionary<string, string> Name, int Version, DateTimeOffset PublishedAt) : ICommand<Unit>;

internal sealed class ApplyProcessPublishedHandler(IKnownProcessRepository processes, IUnitOfWork uow) : ICommandHandler<ApplyProcessPublishedCommand, Unit>
{
    public async Task<Result<Unit>> Handle(ApplyProcessPublishedCommand command, CancellationToken cancellationToken)
    {
        var name = LocalizedText.From(command.Name);
        if (await processes.GetAsync(command.ProcessId, cancellationToken) is { } known)
        {
            known.ApplyPublished(name, command.Version, command.PublishedAt);
        }
        else
        {
            processes.Add(KnownProcess.Published(command.ProcessId, name, command.Version, command.PublishedAt));
        }

        await uow.SaveChangesAsync(cancellationToken);
        return Unit.Value;
    }
}

public sealed record ApplyProcessDeactivatedCommand(string ProcessId, DateTimeOffset DeactivatedAt) : ICommand<Unit>;

internal sealed class ApplyProcessDeactivatedHandler(IKnownProcessRepository processes, IUnitOfWork uow) : ICommandHandler<ApplyProcessDeactivatedCommand, Unit>
{
    public async Task<Result<Unit>> Handle(ApplyProcessDeactivatedCommand command, CancellationToken cancellationToken)
    {
        if (await processes.GetAsync(command.ProcessId, cancellationToken) is { } known)
        {
            known.ApplyDeactivated(command.DeactivatedAt);
        }
        else
        {
            processes.Add(KnownProcess.Tombstone(command.ProcessId, command.DeactivatedAt)); // its publish is still in flight
        }

        await uow.SaveChangesAsync(cancellationToken);
        return Unit.Value;
    }
}
