using System.Text.RegularExpressions;
using Dsp.Platform.Domain.Localization;

namespace Dsp.Workflow.Domain.Processes;

public enum ProcessIssueSeverity
{
    Error,
    Warning,
}

/// <summary>A problem found in a process. Errors block publishing; warnings are shown in the Studio.</summary>
public sealed record ProcessIssue(ProcessIssueSeverity Severity, string Code, string Message, string? StepId = null, string? Field = null);

public sealed record ProcessValidationResult(IReadOnlyList<ProcessIssue> Issues)
{
    public bool IsValid => Issues.All(i => i.Severity != ProcessIssueSeverity.Error);

    public IEnumerable<ProcessIssue> Errors => Issues.Where(i => i.Severity == ProcessIssueSeverity.Error);
}

/// <summary>
/// Checks a process before it is published. Beyond field rules, it checks the graph:
/// <list type="bullet">
/// <item>every step is reachable from the start and every next step exists;</item>
/// <item>the process can end;</item>
/// <item>every loop is entered through one step only (the loop's first step dominates the step that jumps back) — this is what
/// the engine requires to run a loop, and what keeps processes readable;</item>
/// <item>every loop waits for a person (a task or a resubmission), so a loop can never spin on its own.</item>
/// </list>
/// </summary>
public static partial class ProcessValidator
{
    public const int MaxSteps = 200;
    public const int MaxOutcomes = 10;
    public const int MaxDueInHours = 24 * 365;
    public const int MaxBranches = 10;

    /// <summary>Process ids starting with this prefix are reserved for code-first platform workflows.</summary>
    public const string ReservedIdPrefix = "dsp-";

    public static readonly IReadOnlyList<string> OutcomeStyles = ["primary", "secondary", "danger"];

    [GeneratedRegex("^[a-z][a-z0-9]*(-[a-z0-9]+)*$")]
    private static partial Regex KebabCase();

    [GeneratedRegex("^[A-Za-z][A-Za-z0-9]{0,39}$")]
    private static partial Regex OutcomeCode();

    [GeneratedRegex("^[a-z][a-z0-9._-]{0,63}$")]
    private static partial Regex RoleCode();


    [GeneratedRegex("^[a-z][a-z0-9]*(-[a-z0-9]+)*$")]

    private static partial Regex ItemTypeCode();

    [GeneratedRegex("^[A-Za-z_][A-Za-z0-9_]*(/[A-Za-z0-9_]+)*$")]
    private static partial Regex FieldPath();

    [GeneratedRegex("^[A-Z]{3}$")]
    private static partial Regex CurrencyCode();

    [GeneratedRegex("^[A-Za-z][A-Za-z0-9_-]{0,63}$")]
    private static partial Regex NotificationTypeCode();

    public static ProcessValidationResult Validate(ProcessDefinition process, IReadOnlyCollection<string> requiredLanguages)
    {
        var issues = new List<ProcessIssue>();
        void Error(string code, string message, string? step = null, string? field = null) => issues.Add(new(ProcessIssueSeverity.Error, code, message, step, field));
        void Warning(string code, string message, string? step = null, string? field = null) => issues.Add(new(ProcessIssueSeverity.Warning, code, message, step, field));

        void RequireText(LocalizedText? text, string field, string? step, string what)
        {
            if (text is null || text.IsEmpty)
            {
                Error("text-required", $"{what} is required.", step, field);
                return;
            }

            var missing = text.MissingLanguages(requiredLanguages);
            if (missing.Count > 0)
            {
                Error("text-missing-language", $"{what} is missing in: {string.Join(", ", missing)}.", step, field);
            }
        }

        // ---- process fields
        if (process.Format != ProcessDefinition.CurrentFormat)
        {
            Error("format-unsupported", $"Format {process.Format} is not supported (expected {ProcessDefinition.CurrentFormat}).", field: "format");
        }

        if (string.IsNullOrWhiteSpace(process.Id) || process.Id.Length > 64 || !KebabCase().IsMatch(process.Id))
        {
            Error("id-invalid", "The process id must be lower-case kebab-case (a-z, 0-9, '-'), at most 64 characters.", field: "id");
        }
        else if (process.Id.StartsWith(ReservedIdPrefix, StringComparison.Ordinal))
        {
            Error("id-reserved", $"Process ids starting with '{ReservedIdPrefix}' are reserved for the platform.", field: "id");
        }

        RequireText(process.Name, "name", null, "The process name");

        var steps = process.Steps ?? [];
        if (steps.Count == 0)
        {
            Error("steps-required", "A process needs at least one step.", field: "steps");
            return new(issues);
        }

        if (steps.Count > MaxSteps)
        {
            Error("steps-too-many", $"A process can have at most {MaxSteps} steps.", field: "steps");
        }

        // ---- step ids
        var byId = new Dictionary<string, ProcessStep>(StringComparer.Ordinal);
        foreach (var step in steps)
        {
            if (string.IsNullOrWhiteSpace(step.Id) || step.Id.Length > 64 || !KebabCase().IsMatch(step.Id))
            {
                Error("step-id-invalid", "Step ids must be lower-case kebab-case, at most 64 characters.", step.Id, "id");
                continue;
            }

            if (!byId.TryAdd(step.Id, step))
            {
                Error("step-id-duplicate", $"Step id '{step.Id}' is used more than once.", step.Id, "id");
            }
        }

        if (!byId.ContainsKey(process.Start ?? string.Empty))
        {
            Error("start-missing", $"The start step '{process.Start}' does not exist.", field: "start");
        }

        // ---- the process's own statuses
        var statuses = process.Statuses ?? [];
        var statusCodes = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (status, index) in statuses.Select((x, i) => (x, i)))
        {
            var field = $"statuses[{index}]";
            if (string.IsNullOrWhiteSpace(status.Code) || status.Code.Length > 64 || !KebabCase().IsMatch(status.Code))
            {
                Error("status-code-invalid", "Status codes are lower-case kebab-case, at most 64 characters (e.g. awaiting-inspection).", null, field + ".code");
            }
            else if (!statusCodes.Add(status.Code))
            {
                Error("status-code-duplicate", $"Status '{status.Code}' is defined more than once.", null, field + ".code");
            }

            if (!ProcessStatuses.Settable.Contains(status.Stage))
            {
                Error("status-stage-invalid", $"'{status.Stage}' is not a stage a process can set ({string.Join(", ", ProcessStatuses.Settable)}).", null, field + ".stage");
            }

            RequireText(status.InternalName, field + ".internalName", null, $"The officers' name of status '{status.Code}'");
            RequireText(status.ExternalName, field + ".externalName", null, $"The applicants' name of status '{status.Code}'");
        }

        // ---- step fields and transitions
        foreach (var step in byId.Values)
        {
            ValidateStep(step, RequireText, Error, Warning);

            if (step is StatusStep { StatusCode: { Length: > 0 } code } statusStep)
            {
                if (process.FindStatus(code) is not { } own)
                {
                    Error("status-code-missing", $"Status '{code}' is not defined in this process.", step.Id, "statusCode");
                }
                else if (own.Stage != statusStep.Status)
                {
                    Error("status-stage-mismatch", $"Status '{code}' belongs to {own.Stage}, not {statusStep.Status}.", step.Id, "statusCode");
                }
            }

            if (step is TaskStep { Assignment: { Rule: not AssignmentRule.Queue, Step: { Length: > 0 } target } } && byId.GetValueOrDefault(target) is not TaskStep)
            {
                Error("task-assignment-step-invalid", $"'{target}' is not a task step of this process.", step.Id, "assignment.step");
            }

            if (step is ConditionStep cond)
            {
                foreach (var (condition, index) in cond.AllConditions.Select((x, i) => (x, i)))
                {
                    if (condition is { Fact: ProcessFacts.StepResultFact, Step: { Length: > 0 } callStep } && byId.GetValueOrDefault(callStep) is not RestStep)
                    {
                        Error("condition-step-invalid", $"'{callStep}' is not an external call step of this process.", step.Id,
                            cond.Conditions is { Count: > 0 } ? $"conditions[{index}].step" : "condition.step");
                    }

                    if (condition is { Fact: ProcessFacts.TaskOutcomeFact, Step: { Length: > 0 } outcomeStep } && byId.GetValueOrDefault(outcomeStep) is not TaskStep)
                    {
                        Error("condition-step-invalid", $"'{outcomeStep}' is not a task step of this process.", step.Id,
                            cond.Conditions is { Count: > 0 } ? $"conditions[{index}].step" : "condition.step");
                    }
                }
            }

            foreach (var transition in step.Transitions)
            {
                if (transition.Target is null)
                {
                    continue;
                }

                if (transition.Target == step.Id)
                {
                    Error("transition-self", "A step cannot continue to itself.", step.Id, PortField(step, transition));
                }
                else if (!byId.ContainsKey(transition.Target))
                {
                    Error("transition-target-missing", $"Next step '{transition.Target}' does not exist.", step.Id, PortField(step, transition));
                }
            }
        }

        if (issues.Any(i => i.Code is "start-missing" or "step-id-duplicate" or "step-id-invalid" or "transition-target-missing" or "transition-self"))
        {
            return new(issues); // the graph checks below need a well-formed graph
        }

        ValidateGraph(process, byId, Error, Warning);
        return new(issues);
    }

    private static string PortField(ProcessStep step, StepTransition transition) => step switch
    {
        TaskStep => $"outcomes[{transition.Port}].next",
        ParallelStep => $"branches[{transition.Port}].next",
        JoinStep j when j.Mode == JoinMode.Vote => transition.Port == StepPorts.Approved ? "approved" : "rejected",
        ConditionStep => transition.Port == StepPorts.True ? "then" : "else",
        _ when transition.Port == StepPorts.TimedOut => "onTimeout",
        _ when transition.Port == StepPorts.Failed => "onError",
        _ => "next",
    };

    private static void ValidateStep(
        ProcessStep step,
        Action<LocalizedText?, string, string?, string> requireText,
        Action<string, string, string?, string?> error,
        Action<string, string, string?, string?> warning)
    {
        switch (step)
        {
            case StatusStep s:
                if (!ProcessStatuses.Settable.Contains(s.Status))
                {
                    error("status-invalid", $"'{s.Status}' is not a status a process can set ({string.Join(", ", ProcessStatuses.Settable)}).", s.Id, "status");
                }

                break;

            case PaymentStep p:
                if (p.Amount is <= 0)
                {
                    error("payment-amount-invalid", "The amount must be greater than zero (leave it empty to charge the service fee).", p.Id, "amount");
                }

                if (p.Currency is not null && !CurrencyCode().IsMatch(p.Currency))
                {
                    error("payment-currency-invalid", "The currency must be a three-letter ISO code such as AED.", p.Id, "currency");
                }

                if (p.Timeout is { } paymentTimeout)
                {
                    ValidateDuration(paymentTimeout, p.Id, "timeout", error);
                }

                if (p.QuantityField is not null && !FieldPath().IsMatch(p.QuantityField))
                {
                    error("field-path-invalid", "Use the field's path in the form, e.g. renewal/years.", p.Id, "quantityField");
                }

                break;

            case TaskStep t:
                requireText(t.Title, "title", t.Id, "The task title");
                if (string.IsNullOrWhiteSpace(t.Queue) || !RoleCode().IsMatch(t.Queue))
                {
                    error("task-queue-invalid", "The queue must be a role code (lower-case letters, digits, '.', '_' or '-').", t.Id, "queue");
                }

                if (t.DueInHours is { } due && (due < 1 || due > MaxDueInHours))
                {
                    error("task-due-invalid", $"The SLA must be between 1 and {MaxDueInHours} hours.", t.Id, "dueInHours");
                }

                if (t.DueInHours is not null && t.Sla is not null)
                {
                    error("task-sla-duplicate", "Use either the SLA or the legacy due-in-hours, not both.", t.Id, "dueInHours");
                }

                if (t.Sla is { } sla)
                {
                    ValidateDuration(sla.Due, t.Id, "sla.due", error);
                    if (sla.WarnBefore is { } warn)
                    {
                        ValidateDuration(warn, t.Id, "sla.warnBefore", error);
                        if (Durations.ApproximateHours(warn) >= Durations.ApproximateHours(sla.Due))
                        {
                            error("task-sla-warn-invalid", "The warning must come before the due time (shorter than the SLA).", t.Id, "sla.warnBefore");
                        }
                    }

                    if (sla.EscalateTo is { } target && (!RoleCode().IsMatch(target) || target == t.Queue))
                    {
                        error("task-sla-escalate-invalid", "Escalate to another queue (a role code).", t.Id, "sla.escalateTo");
                    }
                }

                if (t.Assignment is { } assignment)
                {
                    if (!Enum.IsDefined(assignment.Rule))
                    {
                        error("task-assignment-invalid", "Choose how the task is assigned.", t.Id, "assignment.rule");
                    }
                    else if (assignment.Rule != AssignmentRule.Queue && string.IsNullOrWhiteSpace(assignment.Step))
                    {
                        error("task-assignment-step-missing", "Choose the step whose officer (or team leader) gets the task.", t.Id, "assignment.step");
                    }
                }

                if (t.Timeout is { } taskTimeout)
                {
                    ValidateDuration(taskTimeout, t.Id, "timeout", error);
                }

                if ((t.Outcomes ?? []).Any(o => string.Equals(o.Code, StepPorts.TimedOut, StringComparison.OrdinalIgnoreCase)))
                {
                    error("outcome-code-reserved", $"'{StepPorts.TimedOut}' is reserved for the task's time-out.", t.Id, "outcomes");
                }

                var outcomes = t.Outcomes ?? [];
                if (outcomes.Count == 0 || outcomes.Count > MaxOutcomes)
                {
                    error("task-outcomes-count", $"A task needs between 1 and {MaxOutcomes} outcomes.", t.Id, "outcomes");
                }

                var codes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var outcome in outcomes)
                {
                    var field = $"outcomes[{outcome.Code}]";
                    if (string.IsNullOrWhiteSpace(outcome.Code) || !OutcomeCode().IsMatch(outcome.Code))
                    {
                        error("outcome-code-invalid", "Outcome codes start with a letter and contain only letters and digits (max 40).", t.Id, field + ".code");
                    }
                    else if (!codes.Add(outcome.Code))
                    {
                        error("outcome-code-duplicate", $"Outcome '{outcome.Code}' is defined more than once.", t.Id, field + ".code");
                    }

                    requireText(outcome.Label, field + ".label", t.Id, $"The label of outcome '{outcome.Code}'");
                    if (!OutcomeStyles.Contains(outcome.Style))
                    {
                        error("outcome-style-invalid", "The outcome style must be primary, secondary or danger.", t.Id, field + ".style");
                    }

                    if (outcome.ReasonList is { } reasonList && !KebabCase().IsMatch(reasonList))
                    {
                        error("outcome-reason-list-invalid", "The reason list is a reference list code in kebab-case, e.g. rejection-reasons.", t.Id, field + ".reasonList");
                    }

                    if (outcome.ReasonsRequired && string.IsNullOrWhiteSpace(outcome.ReasonList))
                    {
                        error("outcome-reasons-without-list", $"Outcome '{outcome.Code}' requires reasons but names no reason list.", t.Id, field + ".reasonList");
                    }
                }

                break;

            case NotificationStep n:
                requireText(n.Title, "title", n.Id, "The notification title");
                requireText(n.Body, "body", n.Id, "The notification message");
                if (string.IsNullOrWhiteSpace(n.NotificationType) || !NotificationTypeCode().IsMatch(n.NotificationType))
                {
                    error("notification-type-invalid", "The notification type must be a type code.", n.Id, "notificationType");
                }

                break;

            case RegistryStep r:
                if (!Enum.IsDefined(r.Action))
                {
                    error("registry-action-invalid", "Choose what the step does: issue, renew, amend, suspend, resume, revoke, cancel, register entity, add or remove a representative, or transfer ownership.", r.Id, "action");
                    break;
                }

                if (r.Action == RegistryAction.Issue)
                {
                    if (string.IsNullOrWhiteSpace(r.ItemType) || !ItemTypeCode().IsMatch(r.ItemType))
                    {
                        error("registry-item-type-invalid", "Choose the type of item to issue.", r.Id, "itemType");
                    }
                }
                else if (r.UnderSubjectItem)
                {
                    error("registry-under-subject-invalid", "Only an issue step can place the new item under the item the application is about.", r.Id, "underSubjectItem");
                }

                var hasTerm = r.Action is RegistryAction.Issue or RegistryAction.Renew;
                if (r.Months is { } months && (!hasTerm || months < 1 || months > 1200))
                {
                    error("registry-months-invalid", "A term applies to issue and renew steps only and must be between 1 and 1200 months.", r.Id, "months");
                }

                if (r.TermField is not null && (!hasTerm || !FieldPath().IsMatch(r.TermField)))
                {
                    error("field-path-invalid", "The term field applies to issue and renew steps, as the field's path in the form (e.g. renewal/years).", r.Id, "termField");
                }

                if (!Enum.IsDefined(r.TermUnit))
                {
                    error("registry-term-unit-invalid", "The term unit must be years or months.", r.Id, "termUnit");
                }

                if (r.PreviousOwnerRole is not null && (r.Action != RegistryAction.TransferOwnership || !ItemTypeCode().IsMatch(r.PreviousOwnerRole)))
                {
                    error("registry-previous-owner-role-invalid", "The previous owner's role applies to transfer ownership steps only, as a role code (e.g. partner).", r.Id, "previousOwnerRole");
                }

                if (r.Note is { Length: > 2000 })
                {
                    error("registry-note-invalid", "The note can be at most 2000 characters.", r.Id, "note");
                }

                break;

            case ConditionStep c:
                var conditions = c.AllConditions;
                if (conditions.Count == 0)
                {
                    error("condition-missing", "Add at least one condition.", c.Id, "conditions");
                }

                if (conditions.Count > 10)
                {
                    error("condition-too-many", "A condition step tests at most 10 conditions.", c.Id, "conditions");
                }

                if (!Enum.IsDefined(c.Match))
                {
                    error("condition-match-invalid", "Match must be all or any.", c.Id, "match");
                }

                for (var i = 0; i < conditions.Count; i++)
                {
                    var condition = conditions[i];
                    var field = c.Conditions is { Count: > 0 } ? $"conditions[{i}]" : "condition";
                    var fact = ProcessFacts.Find(condition?.Fact);
                    if (condition is null || fact is null)
                    {
                        error("condition-fact-unknown", $"Unknown fact '{condition?.Fact}'. Known facts: {string.Join(", ", ProcessFacts.All.Select(f => f.Code))}.", c.Id, $"{field}.fact");
                        continue;
                    }

                    if (fact.Code is ProcessFacts.FieldFact or ProcessFacts.StepResultFact && (string.IsNullOrWhiteSpace(condition.Field) || !FieldPath().IsMatch(condition.Field)))
                    {
                        error("condition-field-invalid", fact.Code == ProcessFacts.FieldFact
                            ? "Use the field's path in the form, e.g. renewal/years."
                            : "Use a path in the answer: status, ok, or body/… (e.g. body/licence/active).", c.Id, $"{field}.field");
                    }

                    if (fact.Code is ProcessFacts.TaskOutcomeFact or ProcessFacts.StepResultFact && string.IsNullOrWhiteSpace(condition.Step))
                    {
                        error("condition-step-missing", fact.Code == ProcessFacts.TaskOutcomeFact
                            ? "Choose the task step whose outcome is tested."
                            : "Choose the external call step whose answer is tested.", c.Id, $"{field}.step");
                    }

                    if (!Enum.IsDefined(condition.Operator) || !ProcessFacts.IsAllowed(fact.Kind, condition.Operator))
                    {
                        error("condition-operator-invalid", $"Operator '{condition.Operator}' cannot be used with '{fact.Code}'.", c.Id, $"{field}.operator");
                    }
                    else if (ProcessFacts.NeedsValue(condition.Operator) && string.IsNullOrWhiteSpace(condition.Value))
                    {
                        error("condition-value-missing", "Enter the value to compare with.", c.Id, $"{field}.value");
                    }
                    else if (fact.Kind == FactKind.Number && ProcessFacts.NeedsValue(condition.Operator)
                        && !decimal.TryParse(condition.Value, System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out _))
                    {
                        error("condition-value-invalid", $"'{fact.Code}' is a number; the value must be a number.", c.Id, $"{field}.value");
                    }
                }

                if (c.Then is null && c.Else is null)
                {
                    warning("condition-no-branches", "Both branches end the process; the condition has no effect.", c.Id, null);
                }

                break;

            case ParallelStep par:
                var branches = par.Branches ?? [];
                if (branches.Count < 2 || branches.Count > MaxBranches)
                {
                    error("parallel-branches-count", $"A parallel step needs between 2 and {MaxBranches} branches.", par.Id, "branches");
                }

                var branchIds = new HashSet<string>(StringComparer.Ordinal);
                foreach (var branch in branches)
                {
                    if (string.IsNullOrWhiteSpace(branch.Id) || !KebabCase().IsMatch(branch.Id))
                    {
                        error("branch-id-invalid", "Branch ids must be lower-case kebab-case.", par.Id, $"branches[{branch.Id}].id");
                    }
                    else if (!branchIds.Add(branch.Id))
                    {
                        error("branch-id-duplicate", $"Branch '{branch.Id}' is defined more than once.", par.Id, $"branches[{branch.Id}].id");
                    }
                }

                break;

            case JoinStep join:
                if (!Enum.IsDefined(join.Mode))
                {
                    error("join-mode-invalid", "Unknown join rule.", join.Id, "mode");
                }

                if (join.Mode == JoinMode.Vote && (join.ApproveOutcomes is null || join.ApproveOutcomes.Count == 0 || join.ApproveOutcomes.Any(string.IsNullOrWhiteSpace)))
                {
                    error("join-approve-outcomes", "Choose which officer decisions count as approval.", join.Id, "approveOutcomes");
                }

                break;

            case WaitForResubmissionStep w:
                if (w.Timeout is { } resubmitTimeout)
                {
                    ValidateDuration(resubmitTimeout, w.Id, "timeout", error);
                }

                break;

            case CertificateStep certificate:
                if (string.IsNullOrWhiteSpace(certificate.Template) || !Dsp.Workflow.Domain.Connectors.RestConnector.CodePattern().IsMatch(certificate.Template))
                {
                    error("certificate-template-invalid", "Choose a certificate layout.", certificate.Id, "template");
                }

                break;

            case RestStep rest:
                if (string.IsNullOrWhiteSpace(rest.Connector) || !Dsp.Workflow.Domain.Connectors.RestConnector.CodePattern().IsMatch(rest.Connector))
                {
                    error("rest-connector-invalid", "Choose a connector.", rest.Id, "connector");
                }

                if (!Enum.IsDefined(rest.Method))
                {
                    error("rest-method-invalid", "Method must be get, post or put.", rest.Id, "method");
                }

                if (string.IsNullOrWhiteSpace(rest.Path) || !rest.Path.StartsWith('/') || rest.Path.Contains("://", StringComparison.Ordinal) || rest.Path.Length > 500)
                {
                    error("rest-path-invalid", "The path starts with / and is added to the connector's address, e.g. /licences/{field:licence/number}.", rest.Id, "path");
                }

                if (rest.Body is not null && rest.Method == RestMethod.Get)
                {
                    error("rest-body-invalid", "A GET call has no body.", rest.Id, "body");
                }

                if (rest.Retries is < 0 or > RestStep.MaxRetries)
                {
                    error("rest-retries-invalid", $"Retries are between 0 and {RestStep.MaxRetries}.", rest.Id, "retries");
                }

                foreach (var (template, where) in new[] { (rest.Path, "path"), (rest.Body?.ToJsonString(), "body") })
                {
                    foreach (var reference in RestTemplate.References(template))
                    {
                        if (RestTemplate.Problem(reference) is { } problem)
                        {
                            error("rest-placeholder-invalid", problem, rest.Id, where);
                        }
                    }
                }

                if (rest.AcceptStatuses?.Any(s => s is < 400 or > 599) == true)
                {
                    error("rest-accept-invalid", "Accepted statuses are error codes between 400 and 599 (e.g. 404).", rest.Id, "acceptStatuses");
                }

                if (rest.OnError is null)
                {
                    error("rest-onerror-missing", "Choose where to go when the call fails (e.g. a manual check task).", rest.Id, "onError");
                }

                break;

            case WaitStep wait:
                if (wait.Duration is null)
                {
                    error("duration-invalid", "Set how long to wait.", wait.Id, "duration");
                }
                else
                {
                    ValidateDuration(wait.Duration, wait.Id, "duration", error);
                }

                break;
        }
    }

    /// <summary>At most a year in any unit (timers far in the future are almost always a mistake).</summary>
    private static void ValidateDuration(ProcessDuration duration, string stepId, string field, Action<string, string, string?, string?> error)
    {
        if (!Enum.IsDefined(duration.Unit) || duration.Amount < 1 || Durations.ApproximateHours(duration) > MaxDueInHours)
        {
            error("duration-invalid", "Durations are 1 or more hours, working hours, days or working days, and at most a year.", stepId, field);
        }
    }

    private static void ValidateGraph(
        ProcessDefinition process,
        Dictionary<string, ProcessStep> byId,
        Action<string, string, string?, string?> error,
        Action<string, string, string?, string?> warning)
    {
        var successors = byId.Values.ToDictionary(
            s => s.Id,
            s => s.Transitions.Where(t => t.Target is not null).Select(t => t.Target!).Distinct().ToList(),
            StringComparer.Ordinal);

        // ---- reachability + back edges (iterative DFS keeps deep processes off the call stack)
        var reachable = new List<string>();
        var visited = new HashSet<string>(StringComparer.Ordinal);
        var onStack = new HashSet<string>(StringComparer.Ordinal);
        var backEdges = new List<(string From, string To)>();
        var stack = new Stack<(string Node, int Next)>();
        stack.Push((process.Start, 0));
        visited.Add(process.Start);
        onStack.Add(process.Start);
        reachable.Add(process.Start);

        while (stack.Count > 0)
        {
            var (node, next) = stack.Pop();
            var targets = successors[node];
            if (next < targets.Count)
            {
                stack.Push((node, next + 1));
                var target = targets[next];
                if (onStack.Contains(target))
                {
                    backEdges.Add((node, target));
                }
                else if (visited.Add(target))
                {
                    onStack.Add(target);
                    reachable.Add(target);
                    stack.Push((target, 0));
                }
            }
            else
            {
                onStack.Remove(node);
            }
        }

        foreach (var unreachable in byId.Keys.Where(id => !visited.Contains(id)))
        {
            error("step-unreachable", "No path from the start step leads to this step.", unreachable, null);
        }

        // ---- the process must be able to end
        if (!reachable.Any(id => byId[id].Transitions.Any(t => t.Target is null)))
        {
            error("process-never-ends", "Every path loops forever: at least one step must end the process (leave its next step empty).", null, null);
        }

        // ---- dominators over the reachable graph (iterative data-flow; processes are small)
        var predecessors = reachable.ToDictionary(id => id, _ => new List<string>(), StringComparer.Ordinal);
        foreach (var id in reachable)
        {
            foreach (var target in successors[id])
            {
                predecessors[target].Add(id);
            }
        }

        var all = new HashSet<string>(reachable, StringComparer.Ordinal);
        var dominators = reachable.ToDictionary(id => id, id => id == process.Start ? new HashSet<string>([id], StringComparer.Ordinal) : new HashSet<string>(all, StringComparer.Ordinal), StringComparer.Ordinal);
        for (var changed = true; changed;)
        {
            changed = false;
            foreach (var id in reachable.Where(id => id != process.Start))
            {
                HashSet<string>? meet = null;
                foreach (var predecessor in predecessors[id])
                {
                    if (meet is null)
                    {
                        meet = new HashSet<string>(dominators[predecessor], StringComparer.Ordinal);
                    }
                    else
                    {
                        meet.IntersectWith(dominators[predecessor]);
                    }
                }

                meet ??= new HashSet<string>(StringComparer.Ordinal);
                meet.Add(id);
                if (!meet.SetEquals(dominators[id]))
                {
                    dominators[id] = meet;
                    changed = true;
                }
            }
        }

        // ---- loops
        foreach (var (from, to) in backEdges)
        {
            if (!dominators[from].Contains(to))
            {
                error("loop-multiple-entries",
                    $"The loop back to '{to}' can be entered without passing through '{to}'. A loop must be entered through its first step only.",
                    from, null);
                continue;
            }

            // Natural loop body: 'to' plus every step that reaches 'from' without passing through 'to'.
            var body = new HashSet<string>(StringComparer.Ordinal) { to, from };
            var work = new Stack<string>([from]);
            while (work.Count > 0)
            {
                foreach (var predecessor in predecessors[work.Pop()])
                {
                    if (body.Add(predecessor))
                    {
                        work.Push(predecessor);
                    }
                }
            }

            if (!body.Any(id => byId[id].WaitsForPerson))
            {
                error("loop-without-wait",
                    $"The loop back to '{to}' never waits for an officer or the citizen, so it would repeat forever. Add a task or a wait-for-resubmission step to it.",
                    from, null);
            }
        }

        ValidateParallelBlocks(process, byId, error);

        // ---- advice
        if (!reachable.Any(id => byId[id] is StatusStep s && ProcessStatuses.Final.Contains(s.Status)))
        {
            warning("no-final-status", "No step sets a final status (Approved or Rejected); applications would stay open after the process ends.", null, null);
        }
    }

    private static void ValidateParallelBlocks(ProcessDefinition process, Dictionary<string, ProcessStep> byId, Action<string, string, string?, string?> error)
    {
        var (blocks, problems) = ParallelBlocks.Analyze(process);
        foreach (var problem in problems)
        {
            error(problem.Code, problem.Message, problem.StepId, problem.Field);
        }

        foreach (var block in blocks)
        {
            var n = block.Branches.Count;
            foreach (var id in block.AllSteps)
            {
                if (byId[id] is StatusStep or PaymentStep or WaitForResubmissionStep)
                {
                    error("branch-step-not-allowed",
                        "Status, payment and wait-for-resubmission steps cannot run inside parallel branches (an application has one status at a time). Put them before the parallel step or after its join.",
                        id, null);
                }
            }

            var join = block.Join;
            if (join.Mode == JoinMode.Count && (join.Count is null || join.Count < 1 || join.Count > n))
            {
                error("join-count-invalid", $"The number of branches to wait for must be between 1 and {n}.", join.Id, "count");
            }

            if (join.Mode == JoinMode.Vote)
            {
                if (join.Required is { } required && (required < 1 || required > n))
                {
                    error("join-required-invalid", $"Approvals needed must be between 1 and {n}.", join.Id, "required");
                }

                foreach (var branch in block.Branches.Where(b => !b.Steps.Any(id => byId[id] is TaskStep)))
                {
                    error("join-vote-needs-task", $"Branch '{branch.BranchId}' has no officer task, so it cannot vote.", block.Parallel.Id, $"branches[{branch.BranchId}]");
                }

                var outcomes = block.AllSteps.Select(id => byId[id]).OfType<TaskStep>().SelectMany(t => t.Outcomes ?? []).Select(o => o.Code).ToHashSet(StringComparer.OrdinalIgnoreCase);
                foreach (var code in (join.ApproveOutcomes ?? []).Where(c => !string.IsNullOrWhiteSpace(c) && !outcomes.Contains(c)))
                {
                    error("join-approve-outcome-unknown", $"No task in this parallel block has the decision '{code}'.", join.Id, "approveOutcomes");
                }
            }
        }
    }
}
