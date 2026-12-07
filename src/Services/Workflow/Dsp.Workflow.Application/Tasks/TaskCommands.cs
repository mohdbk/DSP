using Dsp.Platform.Application.Lists;
using Dsp.Contracts.Access;
using Dsp.Platform.Application.Abstractions;
using Dsp.Platform.Application.Messaging;
using Dsp.Platform.Domain;
using Dsp.Platform.Domain.Localization;
using Dsp.Workflow.Application.Abstractions;
using Dsp.Workflow.Domain.Tasks;

namespace Dsp.Workflow.Application.Tasks;

public sealed record ClaimTaskCommand(Guid Id) : ICommand<Unit>;

internal sealed class ClaimTaskHandler(IHumanTaskRepository repository, ICurrentUser user, IAccessResolver access, IUnitOfWork unitOfWork, LanguageSettings languages)
    : ICommandHandler<ClaimTaskCommand, Unit>
{
    public async Task<Result<Unit>> Handle(ClaimTaskCommand command, CancellationToken cancellationToken)
    {
        var task = await repository.GetAsync(command.Id, cancellationToken);
        if (task is null)
        {
            return HumanTaskErrors.NotFound(command.Id);
        }

        if (!task.IsWorkableBy((await access.GetCurrentAsync(cancellationToken)).Roles))
        {
            return HumanTaskErrors.NotInQueue;
        }

        var result = task.Claim(user.UserId, user.Name);
        if (result.IsFailure)
        {
            return result.Error;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Unit.Value;
    }
}

public sealed record ReleaseTaskCommand(Guid Id) : ICommand<Unit>;

internal sealed class ReleaseTaskHandler(IHumanTaskRepository repository, ICurrentUser user, IAccessResolver access, IUnitOfWork unitOfWork)
    : ICommandHandler<ReleaseTaskCommand, Unit>
{
    public async Task<Result<Unit>> Handle(ReleaseTaskCommand command, CancellationToken cancellationToken)
    {
        var task = await repository.GetAsync(command.Id, cancellationToken);
        if (task is null)
        {
            return HumanTaskErrors.NotFound(command.Id);
        }

        var canForce = (await access.GetCurrentAsync(cancellationToken)).Has(Permissions.Tasks.Reassign);
        var result = task.Release(user.UserId, force: canForce);
        if (result.IsFailure)
        {
            return result.Error;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Unit.Value;
    }
}

public sealed record AssignTaskCommand(Guid Id, string UserId, string? UserName, LocalizedText? Names = null) : ICommand<Unit>;

internal sealed class AssignTaskHandler(IHumanTaskRepository repository, ICurrentUser user, IUnitOfWork unitOfWork, TimeProvider clock, LanguageSettings languages) : ICommandHandler<AssignTaskCommand, Unit>
{
    public async Task<Result<Unit>> Handle(AssignTaskCommand command, CancellationToken cancellationToken)
    {
        var task = await repository.GetAsync(command.Id, cancellationToken);
        if (task is null)
        {
            return HumanTaskErrors.NotFound(command.Id);
        }

        var result = task.Assign(command.UserId?.Trim() ?? string.Empty, AssigneeName.Of(command.Names, command.UserName, languages.Default), user.UserId, clock.GetUtcNow());
        if (result.IsFailure)
        {
            return result.Error;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Unit.Value;
    }
}

/// <summary>
/// <paramref name="Reasons"/>: codes picked from the outcome's reason list; <paramref name="CorrectionFields"/>: the form
/// fields to correct, for outcomes that let the officer choose them.
/// </summary>
public sealed record CompleteTaskCommand(Guid Id, string Outcome, string? Note, IReadOnlyList<string>? Reasons = null, IReadOnlyList<string>? CorrectionFields = null) : ICommand<Unit>;

/// <summary>
/// Completes the task. An open task in one of the officer's queues is claimed implicitly first.
/// The workflow is resumed asynchronously: HumanTaskCompleted is staged in the outbox in the same transaction
/// and its consumer resumes the Elsa bookmark (with retries), so a completed task can never be "lost".
/// </summary>
internal sealed class CompleteTaskHandler(IHumanTaskRepository repository, ICurrentUser user, IAccessResolver access, IUnitOfWork unitOfWork, TimeProvider clock, LanguageSettings languages, IReferenceLists referenceLists)
    : ICommandHandler<CompleteTaskCommand, Unit>
{
    public async Task<Result<Unit>> Handle(CompleteTaskCommand command, CancellationToken cancellationToken)
    {
        var task = await repository.GetAsync(command.Id, cancellationToken);
        if (task is null)
        {
            return HumanTaskErrors.NotFound(command.Id);
        }

        if (task.Status == HumanTaskStatus.Open)
        {
            if (!task.IsWorkableBy((await access.GetCurrentAsync(cancellationToken)).Roles))
            {
                return HumanTaskErrors.NotInQueue;
            }

            var claimed = task.Claim(user.UserId, user.Name);
            if (claimed.IsFailure)
            {
                return claimed.Error;
            }
        }

        var reasons = await ResolveReasonsAsync(task, command, cancellationToken);
        if (reasons.IsFailure)
        {
            return reasons.Error;
        }

        var result = task.Complete(user.UserId, command.Outcome ?? string.Empty, command.Note, clock.GetUtcNow(), reasons.Value, command.CorrectionFields);
        if (result.IsFailure)
        {
            return result.Error;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Unit.Value;
    }

    /// <summary>Turns the picked reason codes into the list's items (code and labels), refusing unknown or inactive codes.</summary>
    private async Task<Result<IReadOnlyList<TaskReason>>> ResolveReasonsAsync(HumanTask task, CompleteTaskCommand command, CancellationToken cancellationToken)
    {
        var codes = (command.Reasons ?? []).Where(c => !string.IsNullOrWhiteSpace(c)).Distinct(StringComparer.Ordinal).ToList();
        var outcome = task.Outcomes.FirstOrDefault(o => string.Equals(o.Code, command.Outcome, StringComparison.OrdinalIgnoreCase));
        if (codes.Count == 0 || outcome?.ReasonList is not { } listCode)
        {
            // Nothing to resolve; the task itself refuses reasons on an outcome without a list.
            return codes.Count == 0 ? Array.Empty<TaskReason>() : codes.Select(c => new TaskReason(c, LocalizedText.Of(("en", c)))).ToList();
        }

        var items = await referenceLists.ActiveItemsAsync(listCode, cancellationToken);
        if (items is null)
        {
            return Error.Validation("Tasks.ReasonListMissing", $"The reason list '{listCode}' does not exist.",
                new Dictionary<string, string[]> { ["reasons"] = [$"The reason list '{listCode}' does not exist."] });
        }

        var unknown = codes.Where(c => items.All(i => i.Code != c)).ToList();
        if (unknown.Count > 0)
        {
            return Error.Validation("Tasks.UnknownReason", "A chosen reason is not an active item of the list.",
                new Dictionary<string, string[]> { ["reasons"] = [$"Unknown or inactive: {string.Join(", ", unknown)}."] });
        }

        return items.Where(i => codes.Contains(i.Code)).Select(i => new TaskReason(i.Code, LocalizedText.From(i.Labels))).ToList();
    }
}

/// <summary>Issued by the "Human task" workflow activity.</summary>
public sealed record CreateHumanTaskCommand(
    Guid TaskId,
    Guid ApplicationId,
    string ReferenceNumber,
    LocalizedText ServiceName,
    LocalizedText Title,
    LocalizedText? Instructions,
    string Queue,
    IReadOnlyList<TaskOutcome> Outcomes,
    string WorkflowInstanceId,
    DateTimeOffset? DueAt,
    DateTimeOffset? WarnAt = null,
    string? EscalateTo = null,
    string? StepId = null,
    Dsp.Workflow.Domain.Processes.TaskAssignment? Assignment = null,
    string? ServiceCode = null,
    LocalizedText? ApplicantName = null) : ICommand<Unit>;

internal sealed class CreateHumanTaskHandler(IHumanTaskRepository repository, IQueueSettingsRepository queues, IUnitOfWork unitOfWork, TimeProvider clock)
    : ICommandHandler<CreateHumanTaskCommand, Unit>
{
    public async Task<Result<Unit>> Handle(CreateHumanTaskCommand c, CancellationToken cancellationToken)
    {
        if (await repository.GetAsync(c.TaskId, cancellationToken) is not null)
        {
            return Unit.Value; // the activity may be re-executed after a crash
        }

        var now = clock.GetUtcNow();
        var task = HumanTask.Create(c.TaskId, c.ApplicationId, c.ReferenceNumber, c.ServiceName, c.Title, c.Instructions,
            c.Queue, c.Outcomes, c.WorkflowInstanceId, now, c.DueAt);
        if (task.IsFailure)
        {
            return task.Error;
        }

        task.Value.SetSla(c.WarnAt, c.EscalateTo);
        task.Value.SetStep(c.StepId);
        task.Value.SetApplicant(c.ServiceCode, c.ApplicantName);
        await AssignmentRules.ApplyAsync(task.Value, c.ApplicationId, c.Assignment, repository, queues, now, cancellationToken);

        repository.Add(task.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Unit.Value;
    }
}

/// <summary>Resolves a task step's assignment rule when the task is created; the task stays in its queue when nobody is found.</summary>
internal static class AssignmentRules
{
    public static async Task ApplyAsync(HumanTask task, Guid applicationId, Dsp.Workflow.Domain.Processes.TaskAssignment? assignment,
        IHumanTaskRepository tasks, IQueueSettingsRepository queues, DateTimeOffset now, CancellationToken ct)
    {
        if (assignment is null || assignment.Rule == Dsp.Workflow.Domain.Processes.AssignmentRule.Queue || string.IsNullOrWhiteSpace(assignment.Step))
        {
            return;
        }

        switch (assignment.Rule)
        {
            case Dsp.Workflow.Domain.Processes.AssignmentRule.SameOfficerAs:
                if (await tasks.FindLatestForStepAsync(applicationId, assignment.Step, completedOnly: true, ct) is { CompletedBy: { } officer } earlier)
                {
                    task.Assign(officer, earlier.AssigneeName ?? LocalizedText.Of(("en", officer)), null, now, $"same officer as step {assignment.Step}");
                }
                else
                {
                    task.NoteAssignment($"no completed task for step {assignment.Step} yet; left in the queue", now);
                }

                break;

            case Dsp.Workflow.Domain.Processes.AssignmentRule.LeaderOf:
                var source = await tasks.FindLatestForStepAsync(applicationId, assignment.Step, completedOnly: false, ct);
                var queue = source?.EscalatedFrom ?? source?.Queue;
                var leaders = queue is null ? [] : (await queues.GetAsync(queue, ct))?.Leaders ?? [];
                if (leaders.Count == 0)
                {
                    task.NoteAssignment(queue is null ? $"step {assignment.Step} has not run yet; left in the queue" : $"queue {queue} has no team leader; left in the queue", now);
                    break;
                }

                QueueLeader? chosen = null;
                var fewest = int.MaxValue;
                foreach (var leader in leaders)
                {
                    var load = await tasks.CountActiveAssignedAsync(leader.UserId, ct);
                    if (load < fewest)
                    {
                        (chosen, fewest) = (leader, load);
                    }
                }

                task.Assign(chosen!.UserId, chosen.Name, null, now, $"team leader of {queue} (step {assignment.Step})");
                break;
        }
    }
}

// ---------- Bulk actions (supervisors) ----------

public enum BulkTaskAction
{
    Assign,
    Release,
}

public sealed record BulkTaskResultDto(Guid Id, bool Succeeded, string? Error);

public sealed record BulkTaskCommand(BulkTaskAction Action, IReadOnlyList<Guid> Ids, string? UserId, string? UserName, LocalizedText? Names = null) : ICommand<IReadOnlyList<BulkTaskResultDto>>;

internal sealed class BulkTaskHandler(IHumanTaskRepository repository, ICurrentUser user, IUnitOfWork unitOfWork, TimeProvider clock, LanguageSettings languages)
    : ICommandHandler<BulkTaskCommand, IReadOnlyList<BulkTaskResultDto>>
{
    public async Task<Result<IReadOnlyList<BulkTaskResultDto>>> Handle(BulkTaskCommand c, CancellationToken cancellationToken)
    {
        var ids = (c.Ids ?? []).Distinct().ToList();
        if (ids.Count is 0 or > 200)
        {
            return Error.Validation("Tasks.BulkInvalid", "Choose 1 to 200 tasks.", new Dictionary<string, string[]> { ["ids"] = ["Choose 1 to 200 tasks."] });
        }

        if (c.Action == BulkTaskAction.Assign && string.IsNullOrWhiteSpace(c.UserId))
        {
            return Error.Validation("Tasks.AssigneeRequired", "Choose the officer.", new Dictionary<string, string[]> { ["userId"] = ["An assignee is required."] });
        }

        var now = clock.GetUtcNow();
        var found = (await repository.GetManyAsync(ids, cancellationToken)).ToDictionary(t => t.Id);
        var name = AssigneeName.Of(c.Names, c.UserName, languages.Default);
        var results = new List<BulkTaskResultDto>();
        foreach (var id in ids)
        {
            if (!found.TryGetValue(id, out var task))
            {
                results.Add(new BulkTaskResultDto(id, false, "Task not found."));
                continue;
            }

            var result = c.Action == BulkTaskAction.Assign
                ? task.Assign(c.UserId!.Trim(), name, user.UserId, now)
                : task.Release(user.UserId, force: true, now);
            results.Add(new BulkTaskResultDto(id, result.IsSuccess, result.IsFailure ? result.Error.Description : null));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return results;
    }
}

/// <summary>Claims the most urgent open task in my queues (earliest due, then oldest) and returns it.</summary>
public sealed record ClaimNextTaskCommand : ICommand<HumanTaskDto>;

internal sealed class ClaimNextTaskHandler(IHumanTaskRepository tasks, ICurrentUser user, IAccessResolver access, IListExecutor lists, IUnitOfWork uow, TimeProvider clock)
    : ICommandHandler<ClaimNextTaskCommand, HumanTaskDto>
{
    public async Task<Result<HumanTaskDto>> Handle(ClaimNextTaskCommand command, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var available = await TaskLists.ScopeAsync(TaskScope.Available, tasks, user, access, cancellationToken);
        var candidates = await lists.ExecuteAsync(available!.Where(t => t.Status == HumanTaskStatus.Open), TaskLists.Spec(user.UserId, now),
            ListRequest.Default with { PageSize = 5 }, cancellationToken);
        foreach (var candidate in candidates.Value.Items)
        {
            if (await tasks.GetAsync(candidate.Id, cancellationToken) is { } task && task.Claim(user.UserId, user.Name, now).IsSuccess)
            {
                await uow.SaveChangesAsync(cancellationToken);
                return task.ToDto(now);
            }
        }

        return Error.NotFound("Tasks.NoneAvailable", "There are no open tasks in your queues.");
    }
}

/// <summary>The assignee's name as given: per language (from the staff directory), else one name in the default language.</summary>
internal static class AssigneeName
{
    public static LocalizedText Of(LocalizedText? names, string? name, string defaultLanguage)
    {
        if (names is { IsEmpty: false })
        {
            var trimmed = names.Values.Where(v => !string.IsNullOrWhiteSpace(v.Value)).Select(v => (v.Key, v.Value.Trim())).ToArray();
            if (trimmed.Length > 0)
            {
                return LocalizedText.Of(trimmed);
            }
        }

        return string.IsNullOrWhiteSpace(name) ? LocalizedText.Empty : LocalizedText.Of((defaultLanguage, name.Trim()));
    }
}
