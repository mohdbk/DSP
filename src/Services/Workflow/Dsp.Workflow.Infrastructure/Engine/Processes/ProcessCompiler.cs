using ApplicationStatusLabel = Dsp.Contracts.Workflow.ApplicationStatusLabel;
using System.Globalization;
using System.Text.Json;
using Dsp.Workflow.Domain.Processes;
using Dsp.Workflow.Infrastructure.Engine.Activities;
using Elsa.Workflows;
using Elsa.Workflows.Activities.Flowchart.Activities;
using Elsa.Workflows.Activities.Flowchart.Models;
using Elsa.Workflows.Models;

namespace Dsp.Workflow.Infrastructure.Engine.Processes;

/// <summary>
/// Compiles a validated <see cref="ProcessDefinition"/> into an Elsa flowchart: one DSP activity per step (activity id =
/// step id), one connection per transition (source port = step port: "Done", "True"/"False" or the task outcome code).
/// <para>
/// Every input is a literal — no C# delegates, no script expressions — so the result serialises to plain Elsa JSON and is
/// materialised by Elsa's own JSON materializer when an instance runs. Each published engine version therefore carries its
/// own snapshot, and running applications keep the version they started on.
/// </para>
/// </summary>
public static class ProcessCompiler
{
    /// <summary>Id of the root flowchart; contains '_' so it can never clash with a (kebab-case) step id.</summary>
    public const string RootId = "dsp_process";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static Flowchart Compile(ProcessDefinition process)
    {
        // Structural safety net; required languages are checked by the caller against the platform settings.
        if (ProcessValidator.Validate(process, requiredLanguages: []).Errors.FirstOrDefault() is { } error)
        {
            throw new InvalidOperationException($"Process '{process.Id}' is not valid: {error.Message} (step '{error.StepId}', {error.Code}).");
        }

        var (blocks, _) = ParallelBlocks.Analyze(process);
        var scope = new CompileScope(
            process,
            process.Steps.ToDictionary(s => s.Id, StringComparer.Ordinal),
            blocks.ToDictionary(b => b.Parallel.Id, StringComparer.Ordinal),
            ParallelBlocks.InnermostBranch(blocks));

        // The top level holds every step outside parallel branches; each join folds into its parallel step.
        var topLevel = process.Steps.Where(s => !scope.Innermost.ContainsKey(s.Id) && s is not JoinStep).Select(s => s.Id);
        return BuildFlowchart(RootId, topLevel, process.Start, branchPath: [], scope);
    }

    private sealed record CompileScope(
        ProcessDefinition Process,
        IReadOnlyDictionary<string, ProcessStep> Steps,
        IReadOnlyDictionary<string, ParallelBlock> Blocks,
        IReadOnlyDictionary<string, BranchRegion> Innermost);

    /// <summary>
    /// One flowchart per level: the top level, and one per parallel branch (recursively for nested blocks). Arrows that
    /// leave the level (a branch reaching its join) simply end that flowchart.
    /// </summary>
    private static Flowchart BuildFlowchart(string id, IEnumerable<string> stepIds, string? start, IReadOnlyList<string> branchPath, CompileScope scope)
    {
        var activities = new Dictionary<string, IActivity>(StringComparer.Ordinal);
        foreach (var stepId in stepIds)
        {
            var step = scope.Steps[stepId];
            activities[stepId] = step is ParallelStep parallel
                ? BuildParallel(scope.Blocks[parallel.Id], branchPath, scope)
                : CompileStep(step, branchPath, scope);
        }

        var connections = new List<Connection>();
        foreach (var (stepId, activity) in activities)
        {
            var step = scope.Steps[stepId];
            // A parallel block leaves through its join's exits.
            var exits = step is ParallelStep p ? scope.Blocks[p.Id].Join.Transitions : step.Transitions;
            foreach (var transition in exits)
            {
                if (transition.Target is not null && activities.TryGetValue(transition.Target, out var target))
                {
                    connections.Add(new Connection(new Endpoint(activity, transition.Port), new Endpoint(target, "In")));
                }
            }
        }

        return new Flowchart
        {
            Id = id,
            Start = start is not null && activities.TryGetValue(start, out var first) ? first : null,
            Activities = [.. activities.Values],
            Connections = connections,
        };
    }

    private static DspParallel BuildParallel(ParallelBlock block, IReadOnlyList<string> outerPath, CompileScope scope)
    {
        var join = block.Join;
        var branches = block.Branches.Select(region =>
        {
            var direct = region.Steps.Where(id => scope.Innermost[id].Key == region.Key && scope.Steps[id] is not JoinStep);
            // '_' keeps generated ids apart from step ids (which are kebab-case).
            return (IActivity)BuildFlowchart($"{block.Parallel.Id}_branch_{region.BranchId}", direct, region.FirstStep, [.. outerPath, region.Key], scope);
        }).ToList();

        return new DspParallel
        {
            Id = block.Parallel.Id,
            Name = block.Parallel.Id,
            Branches = branches,
            BranchKeys = new(block.Branches.Select(b => b.Key).ToList()),
            Mode = new(JsonNamingPolicy.CamelCase.ConvertName(join.Mode.ToString())),
            Count = new(join.Count),
            ApproveOutcomes = new((join.ApproveOutcomes ?? []).ToList()),
            Required = new(join.Required),
        };
    }

    private static readonly JsonSerializerOptions LabelJson = new(JsonSerializerDefaults.Web);

    private static IActivity CompileStep(ProcessStep step, IReadOnlyList<string> branchPath, CompileScope scope)
    {
        IActivity activity = step switch
        {
            StatusStep s => new SetApplicationStatus
            {
                Status = new(s.Status),
                Note = new((string?)null),
                IncludeTaskNote = new(s.IncludeTaskNote),
                // The process's own status travels with the stage: its names are fixed when the version is published.
                StatusLabel = new(scope.Process.FindStatus(s.StatusCode) is { } own
                    ? JsonSerializer.Serialize(new ApplicationStatusLabel(own.Code, own.InternalName.Values, own.ExternalName.Values), LabelJson)
                    : null),
            },
            PaymentStep p => new CollectPayment
            {
                Amount = new(p.Amount),
                Currency = new(p.Currency),
                QuantityField = new(p.QuantityField),
                Timeout = new(StepTimers.ToJson(p.Timeout)),
            },
            TaskStep t => new HumanTask
            {
                Title = new(t.Title.ToJson()),
                Instructions = new(t.Instructions is { IsEmpty: false } i ? i.ToJson() : null),
                Queue = new(t.Queue),
                Outcomes = new(t.Outcomes.Select(o => o.Code).ToList()),
                OutcomeDetails = new(JsonSerializer.Serialize(
                    t.Outcomes.Select(o => new { o.Code, o.Label, o.RequiresNote, o.Style, o.ReasonList, o.ReasonsRequired, o.SelectFields }), Json)),
                DueInHours = new(t.DueInHours),
                Sla = new(StepTimers.ToJson(t.Sla)),
                Assignment = new(StepTimers.ToJson(t.Assignment)),
                Timeout = new(StepTimers.ToJson(t.Timeout)),
                BranchKey = new(branchPath.Count > 0 ? branchPath[^1] : null),
                BranchPath = new(branchPath.Count > 0 ? branchPath.ToList() : null),
            },
            WaitForResubmissionStep w => new WaitForResubmission { Timeout = new(StepTimers.ToJson(w.Timeout)) },
            WaitStep wait => new DspWait
            {
                Duration = new(StepTimers.ToJson(wait.Duration)!),
                BranchPath = new(branchPath.Count > 0 ? branchPath.ToList() : null),
            },
            NotificationStep n => new SendNotification
            {
                NotificationType = new(n.NotificationType),
                Title = new(n.Title.ToJson()),
                Body = new(n.Body.ToJson()),
                Audience = new(JsonNamingPolicy.CamelCase.ConvertName(n.Audience.ToString())),
                BranchPath = new(branchPath.Count > 0 ? branchPath.ToList() : null),
            },
            RegistryStep r => new RegistryOperation
            {
                Action = new(JsonNamingPolicy.CamelCase.ConvertName(r.Action.ToString())),
                ItemType = new(r.ItemType),
                UnderSubjectItem = new(r.UnderSubjectItem),
                Months = new(r.Months),
                TermField = new(r.TermField),
                TermUnit = new(JsonNamingPolicy.CamelCase.ConvertName(r.TermUnit.ToString())),
                Note = new(r.Note),
                PreviousOwnerRole = new(r.PreviousOwnerRole),
                BranchPath = new(branchPath.Count > 0 ? branchPath.ToList() : null),
            },
            CertificateStep certificate => new IssueCertificateActivity
            {
                Template = new(certificate.Template),
                BranchPath = new(branchPath.Count > 0 ? branchPath.ToList() : null),
            },
            RestStep rest => new RestCall
            {
                Connector = new(rest.Connector),
                Method = new(JsonNamingPolicy.CamelCase.ConvertName(rest.Method.ToString())),
                Path = new(rest.Path),
                Body = new(rest.Body?.ToJsonString()),
                AcceptStatuses = new(rest.AcceptStatuses?.ToList()),
                Retries = new(rest.Retries),
                BranchPath = new(branchPath.Count > 0 ? branchPath.ToList() : null),
            },
            ConditionStep c => new DspCondition
            {
                Conditions = new(StepTimers.ToJson(c.AllConditions)),
                Match = new(JsonNamingPolicy.CamelCase.ConvertName(c.Match.ToString())),
            },
            _ => throw new NotSupportedException($"Step type {step.GetType().Name} cannot be compiled."),
        };

        activity.Id = step.Id;
        activity.Name = step.Id;
        return activity;
    }
}
