using Dsp.Platform.Domain.Conditions;
using System.Text.Json;
using Dsp.Platform.Domain.Localization;
using Dsp.Workflow.Domain.Processes;

namespace Dsp.Workflow.Domain.Tests;

public class ProcessValidatorTests
{
    private static readonly string[] Languages = ["ar", "en"];

    private static LocalizedText L(string en, string ar) => LocalizedText.Of(("en", en), ("ar", ar));

    internal static ProcessDefinition Sample() =>
        ProcessJson.Deserialize(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Samples", "standard-approval.process.json")));

    private static ProcessValidationResult Validate(ProcessDefinition process) => ProcessValidator.Validate(process, Languages);

    private static ProcessDefinition Replace(ProcessDefinition process, string id, Func<ProcessStep, ProcessStep> change) =>
        process with { Steps = [.. process.Steps.Select(s => s.Id == id ? change(s) : s)] };

    private static ProcessDefinition Add(ProcessDefinition process, params ProcessStep[] steps) =>
        process with { Steps = [.. process.Steps, .. steps] };

    private static void AssertError(ProcessValidationResult result, string code, string? step = null)
    {
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.Code == code && (step is null || e.StepId == step));
    }

    [Theory]
    [InlineData(-1, true)]
    [InlineData(0, false)]
    [InlineData(5, false)]
    [InlineData(6, true)]
    public void External_call_retries_are_between_0_and_5(int retries, bool invalid)
    {
        var call = new RestStep { Id = "lookup", Connector = "licensing", Path = "/licences", Retries = retries };
        var errors = Validate(Add(Sample(), call)).Errors.Where(e => e.Code == "rest-retries-invalid").ToList();
        Assert.Equal(invalid, errors.Count == 1);
    }

    private static TaskStep TaskOf(string id, params (string Code, string? Next)[] outcomes) => new()
    {
        Id = id,
        Title = L("Check", "تحقق"),
        Queue = "officer",
        Outcomes = [.. outcomes.Select(o => new TaskStepOutcome { Code = o.Code, Label = L(o.Code, o.Code), Next = o.Next })],
    };

    // ---- format

    [Fact]
    public void The_sample_standard_approval_is_valid_without_warnings()
    {
        var result = Validate(Sample());

        Assert.True(result.IsValid, string.Join("\n", result.Issues));
        Assert.Empty(result.Issues);
    }

    [Fact]
    public void Json_round_trips_and_uses_camel_case()
    {
        var sample = Sample();
        var json = ProcessJson.Serialize(sample);
        var again = ProcessJson.Deserialize(json);

        Assert.Equal(json, ProcessJson.Serialize(again));
        Assert.Contains("\"type\":\"condition\"", json);
        Assert.Contains("\"operator\":\"greaterThan\"", json);
        Assert.Contains("\"waitForResubmission\"", json);
        Assert.DoesNotContain("\"next\":null", json);
    }

    [Fact]
    public void Step_type_may_come_after_other_properties()
    {
        var process = ProcessJson.Deserialize("""
            {"id":"p","name":{"en":"P","ar":"P"},"start":"a",
             "steps":[{"id":"a","status":"Approved","type":"status"}]}
            """);

        Assert.IsType<StatusStep>(process.Steps[0]);
    }

    [Fact]
    public void Unknown_step_types_are_rejected()
    {
        Assert.ThrowsAny<JsonException>(() => ProcessJson.Deserialize("""
            {"id":"p","name":{"en":"P"},"start":"a","steps":[{"type":"script","id":"a"}]}
            """));
    }

    // ---- fields

    [Theory]
    [InlineData("Bad Id")]
    [InlineData("UPPER")]
    [InlineData("trailing-")]
    [InlineData("")]
    public void Process_id_must_be_kebab_case(string id) => AssertError(Validate(Sample() with { Id = id }), "id-invalid");

    [Fact]
    public void Platform_prefix_is_reserved() => AssertError(Validate(Sample() with { Id = "dsp-default-approval" }), "id-reserved");

    [Fact]
    public void Texts_need_every_required_language()
    {
        var result = Validate(Replace(Sample(), "review", s => ((TaskStep)s) with { Title = LocalizedText.Of(("en", "Review")) }));

        AssertError(result, "text-missing-language", "review");
        Assert.Contains("ar", result.Errors.Single(e => e.Code == "text-missing-language").Message);
    }

    [Fact]
    public void Status_must_be_one_a_process_may_set()
    {
        AssertError(Validate(Replace(Sample(), "approved", s => ((StatusStep)s) with { Status = "Submitted" })), "status-invalid", "approved");
        Assert.DoesNotContain(Validate(Replace(Sample(), "approved", s => ((StatusStep)s) with { Status = "Cancelled" })).Issues, i => i.Code == "status-invalid");
        AssertError(Validate(Replace(Sample(), "approved", s => ((StatusStep)s) with { Status = "Done" })), "status-invalid", "approved");
    }

    [Fact]
    public void Task_outcomes_are_unique_and_well_formed()
    {
        var duplicate = Replace(Sample(), "review", s => ((TaskStep)s) with
        {
            Outcomes = [.. ((TaskStep)s).Outcomes, new TaskStepOutcome { Code = "approve", Label = L("A", "A"), Next = "approved" }],
        });
        AssertError(Validate(duplicate), "outcome-code-duplicate", "review");

        var badCode = Replace(Sample(), "review", s => ((TaskStep)s) with { Outcomes = [new TaskStepOutcome { Code = "Send back", Label = L("A", "A") }] });
        AssertError(Validate(badCode), "outcome-code-invalid", "review");

        var badStyle = Replace(Sample(), "review", s => ((TaskStep)s) with { Outcomes = [new TaskStepOutcome { Code = "Ok", Label = L("A", "A"), Style = "loud" }] });
        AssertError(Validate(badStyle), "outcome-style-invalid", "review");

        AssertError(Validate(Replace(Sample(), "review", s => ((TaskStep)s) with { Outcomes = [] })), "task-outcomes-count", "review");
    }

    [Fact]
    public void Task_queue_and_sla_are_checked()
    {
        AssertError(Validate(Replace(Sample(), "review", s => ((TaskStep)s) with { Queue = "Senior Officers" })), "task-queue-invalid", "review");
        AssertError(Validate(Replace(Sample(), "review", s => ((TaskStep)s) with { DueInHours = 0 })), "task-due-invalid", "review");
    }

    [Fact]
    public void Payment_amount_and_currency_are_checked()
    {
        AssertError(Validate(Replace(Sample(), "pay", s => ((PaymentStep)s) with { Amount = 0 })), "payment-amount-invalid", "pay");
        AssertError(Validate(Replace(Sample(), "pay", s => ((PaymentStep)s) with { Currency = "dirham" })), "payment-currency-invalid", "pay");
        Assert.True(Validate(Replace(Sample(), "pay", s => ((PaymentStep)s) with { Amount = 150, Currency = "AED" })).IsValid);
    }

    [Fact]
    public void Conditions_use_known_facts_and_compatible_operators()
    {
        static ProcessDefinition With(ProcessCondition c) =>
            Replace(Sample(), "fee-due", s => ((ConditionStep)s) with { Condition = c });

        AssertError(Validate(With(new("age", ConditionOperator.GreaterThan, "18"))), "condition-fact-unknown", "fee-due");
        AssertError(Validate(With(new("currency", ConditionOperator.GreaterThan, "AED"))), "condition-operator-invalid", "fee-due");
        AssertError(Validate(With(new("fee", ConditionOperator.GreaterThan, "ten"))), "condition-value-invalid", "fee-due");
        Assert.True(Validate(With(new("currency", ConditionOperator.Equal, "AED"))).IsValid);
    }

    // ---- graph

    [Fact]
    public void Start_and_next_steps_must_exist()
    {
        AssertError(Validate(Sample() with { Start = "nowhere" }), "start-missing");
        AssertError(Validate(Replace(Sample(), "pay", s => ((PaymentStep)s) with { Next = "nowhere" })), "transition-target-missing", "pay");
    }

    [Fact]
    public void Step_ids_are_unique() =>
        AssertError(Validate(Add(Sample(), new StatusStep { Id = "approved", Status = "Approved" })), "step-id-duplicate", "approved");

    [Fact]
    public void A_step_cannot_continue_to_itself() =>
        AssertError(Validate(Replace(Sample(), "under-review", s => ((StatusStep)s) with { Next = "under-review" })), "transition-self", "under-review");

    [Fact]
    public void Every_step_must_be_reachable() =>
        AssertError(Validate(Add(Sample(), new StatusStep { Id = "orphan", Status = "Approved" })), "step-unreachable", "orphan");

    [Fact]
    public void A_process_that_can_never_end_is_rejected()
    {
        var process = new ProcessDefinition
        {
            Id = "endless",
            Name = L("Endless", "بلا نهاية"),
            Start = "a",
            Steps = [new StatusStep { Id = "a", Status = "UnderReview", Next = "b" }, TaskOf("b", ("Again", "a"))],
        };

        AssertError(Validate(process), "process-never-ends");
    }

    [Fact]
    public void A_loop_without_a_person_in_it_is_rejected()
    {
        // under-review → check → (fee > 0) → under-review : nothing waits, it would spin forever.
        var process = new ProcessDefinition
        {
            Id = "spin",
            Name = L("Spin", "دوران"),
            Start = "under-review",
            Steps =
            [
                new StatusStep { Id = "under-review", Status = "UnderReview", Next = "check" },
                new ConditionStep { Id = "check", Condition = new("fee", ConditionOperator.GreaterThan, "0"), Then = "under-review", Else = "approved" },
                new StatusStep { Id = "approved", Status = "Approved" },
            ],
        };

        AssertError(Validate(process), "loop-without-wait", "check");
    }

    [Fact]
    public void A_loop_entered_from_two_places_is_rejected()
    {
        // first ⇄ second, but the condition can jump straight into 'second': the loop has two entries.
        var process = new ProcessDefinition
        {
            Id = "two-entries",
            Name = L("Two entries", "مدخلان"),
            Start = "check",
            Steps =
            [
                new ConditionStep { Id = "check", Condition = new("fee", ConditionOperator.GreaterThan, "0"), Then = "first", Else = "second" },
                TaskOf("first", ("Next", "second"), ("Done", null)),
                TaskOf("second", ("Back", "first"), ("Done", null)),
            ],
        };

        AssertError(Validate(process), "loop-multiple-entries");
    }

    [Fact]
    public void Several_tasks_in_sequence_with_escalation_are_valid()
    {
        var process = new ProcessDefinition
        {
            Id = "two-level-review",
            Name = L("Two-level review", "مراجعة على مستويين"),
            Start = "under-review",
            Steps =
            [
                new StatusStep { Id = "under-review", Status = "UnderReview", Next = "officer-review" },
                TaskOf("officer-review", ("Recommend", "manager-review"), ("Reject", "rejected")),
                TaskOf("manager-review", ("Approve", "approved"), ("Reject", "rejected"), ("SendBack", "officer-review")),
                new StatusStep { Id = "approved", Status = "Approved" },
                new StatusStep { Id = "rejected", Status = "Rejected", IncludeTaskNote = true },
            ],
        };

        var result = Validate(process);
        Assert.True(result.IsValid, string.Join("\n", result.Issues));
    }

    [Fact]
    public void Missing_final_status_is_a_warning_only()
    {
        var process = new ProcessDefinition
        {
            Id = "notify-only",
            Name = L("Notify", "إشعار"),
            Start = "notify",
            Steps = [new NotificationStep { Id = "notify", Title = L("Hi", "مرحبا"), Body = L("Body", "نص") }],
        };

        var result = Validate(process);
        Assert.True(result.IsValid);
        Assert.Contains(result.Issues, i => i.Code == "no-final-status" && i.Severity == ProcessIssueSeverity.Warning);
    }

    // ---- registry steps

    private static ProcessDefinition RegistryProcess(RegistryStep step) => new()
    {
        Id = "registry",
        Name = L("Registry", "سجل"),
        Start = step.Id,
        Steps = [step with { Next = "done" }, new StatusStep { Id = "done", Status = "Approved" }],
    };

    [Fact]
    public void Registry_issue_needs_an_item_type()
    {
        AssertError(Validate(RegistryProcess(new RegistryStep { Id = "issue", Action = RegistryAction.Issue })), "registry-item-type-invalid", "issue");
        Assert.True(Validate(RegistryProcess(new RegistryStep { Id = "issue", Action = RegistryAction.Issue, ItemType = "trade-licence", UnderSubjectItem = true })).IsValid);
    }

    [Fact]
    public void Registry_months_and_parent_only_where_they_apply()
    {
        AssertError(Validate(RegistryProcess(new RegistryStep { Id = "s", Action = RegistryAction.Suspend, Months = 12 })), "registry-months-invalid", "s");
        AssertError(Validate(RegistryProcess(new RegistryStep { Id = "r", Action = RegistryAction.Renew, Months = 0 })), "registry-months-invalid", "r");
        AssertError(Validate(RegistryProcess(new RegistryStep { Id = "a", Action = RegistryAction.Amend, UnderSubjectItem = true })), "registry-under-subject-invalid", "a");
        Assert.True(Validate(RegistryProcess(new RegistryStep { Id = "r", Action = RegistryAction.Renew, Months = 24 })).IsValid);
    }

    [Fact]
    public void Terms_and_quantities_come_from_valid_form_paths()
    {
        Assert.True(Validate(RegistryProcess(new RegistryStep { Id = "i", Action = RegistryAction.Issue, ItemType = "trade-licence", TermField = "licence/years" })).IsValid);
        Assert.True(Validate(RegistryProcess(new RegistryStep { Id = "r", Action = RegistryAction.Renew, Months = 36 })).IsValid);
        AssertError(Validate(RegistryProcess(new RegistryStep { Id = "r", Action = RegistryAction.Renew, TermField = "bad path!" })), "field-path-invalid", "r");
        AssertError(Validate(RegistryProcess(new RegistryStep { Id = "s", Action = RegistryAction.Suspend, TermField = "years" })), "field-path-invalid", "s");

        var pay = new ProcessDefinition
        {
            Id = "pay",
            Name = L("Pay", "دفع"),
            Start = "pay",
            Steps = [new PaymentStep { Id = "pay", QuantityField = "renewal/years", Next = "done" }, new StatusStep { Id = "done", Status = "Approved" }],
        };
        Assert.True(Validate(pay).IsValid);
        AssertError(Validate(Replace(pay, "pay", _ => new PaymentStep { Id = "pay", QuantityField = "/x", Next = "done" })), "field-path-invalid", "pay");
    }

    [Fact]
    public void Registry_steps_and_audience_round_trip_through_json()
    {
        var process = RegistryProcess(new RegistryStep { Id = "issue", Action = RegistryAction.Issue, ItemType = "branch", UnderSubjectItem = true });
        process = process with
        {
            Steps = [.. process.Steps, new NotificationStep { Id = "n", Audience = NotificationAudience.Representatives, Title = L("T", "ع"), Body = L("B", "ن") }],
        };
        var json = ProcessJson.Serialize(process);
        Assert.Contains("\"type\":\"registry\"", json.Replace(" ", string.Empty));
        Assert.Contains("\"action\":\"issue\"", json.Replace(" ", string.Empty));
        Assert.Contains("\"audience\":\"representatives\"", json.Replace(" ", string.Empty));
        var back = ProcessJson.Deserialize(json);
        Assert.Equal(RegistryAction.Issue, back.Steps.OfType<RegistryStep>().Single().Action);
        Assert.Equal(NotificationAudience.Representatives, back.Steps.OfType<NotificationStep>().Single().Audience);
    }

    // ---- timers and SLAs

    private static ProcessDefinition TimedProcess(params ProcessStep[] steps) => new()
    {
        Id = "timed",
        Name = L("Timed", "مؤقت"),
        Start = steps[0].Id,
        Steps =
        [
            .. steps,
            .. steps.Any(s => s.Transitions.Any(t => t.Target == "cancel")) ? [new StatusStep { Id = "cancel", Status = "Cancelled" }] : Array.Empty<ProcessStep>(),
            new StatusStep { Id = "done", Status = "Approved" },
        ],
    };

    [Fact]
    public void Time_outs_add_a_timed_out_exit_and_processes_may_cancel()
    {
        var payment = new PaymentStep { Id = "pay", Timeout = new ProcessDuration(7, DurationUnit.Days), OnTimeout = "cancel", Next = "done" };
        Assert.Contains(payment.Transitions, t => t.Port == StepPorts.TimedOut && t.Target == "cancel");
        Assert.True(Validate(TimedProcess(payment)).IsValid);
        Assert.DoesNotContain(new PaymentStep { Id = "p", Next = "done" }.Transitions, t => t.Port == StepPorts.TimedOut);
    }

    [Fact]
    public void Durations_slas_and_reserved_outcomes_are_checked()
    {
        AssertError(Validate(TimedProcess(new WaitStep { Id = "w", Duration = new ProcessDuration(0, DurationUnit.Days), Next = "done" })), "duration-invalid", "w");
        AssertError(Validate(TimedProcess(new WaitStep { Id = "w", Duration = new ProcessDuration(400, DurationUnit.Days), Next = "done" })), "duration-invalid", "w");
        Assert.True(Validate(TimedProcess(new WaitStep { Id = "w", Duration = new ProcessDuration(10, DurationUnit.WorkingDays), Next = "done" })).IsValid);

        TaskStep Task(TaskSla? sla = null, string code = "Approve", int? dueInHours = null) => new()
        {
            Id = "t", Title = L("T", "م"), Queue = "officer", Sla = sla, DueInHours = dueInHours,
            Outcomes = [new TaskStepOutcome { Code = code, Label = L("A", "م"), Next = "done" }],
        };

        Assert.True(Validate(TimedProcess(Task(new TaskSla { Due = new(3, DurationUnit.WorkingDays), WarnBefore = new(4, DurationUnit.WorkingHours), EscalateTo = "supervisor" }))).IsValid);
        AssertError(Validate(TimedProcess(Task(new TaskSla { Due = new(1, DurationUnit.WorkingDays), WarnBefore = new(2, DurationUnit.WorkingDays) }))), "task-sla-warn-invalid", "t");
        AssertError(Validate(TimedProcess(Task(new TaskSla { Due = new(1, DurationUnit.Days), EscalateTo = "officer" }))), "task-sla-escalate-invalid", "t");
        AssertError(Validate(TimedProcess(Task(new TaskSla { Due = new(1, DurationUnit.Days) }, dueInHours: 8))), "task-sla-duplicate", "t");
        AssertError(Validate(TimedProcess(Task(code: "TimedOut"))), "outcome-code-reserved", "t");
    }

    [Fact]
    public void A_loop_through_a_wait_step_is_allowed()
    {
        var process = new ProcessDefinition
        {
            Id = "reminder-loop",
            Name = L("Loop", "حلقة"),
            Start = "check",
            Steps =
            [
                new ConditionStep { Id = "check", Condition = new ProcessCondition("fee", ConditionOperator.GreaterThan, "0"), Then = "remind", Else = "done" },
                new NotificationStep { Id = "remind", Title = L("Reminder", "تذكير"), Body = L("Please pay", "يرجى الدفع"), Next = "wait" },
                new WaitStep { Id = "wait", Duration = new ProcessDuration(3, DurationUnit.Days), Next = "check" },
                new StatusStep { Id = "done", Status = "Approved" },
            ],
        };
        Assert.DoesNotContain(Validate(process).Issues, i => i.Severity == ProcessIssueSeverity.Error);
    }

    // ---- assignment rules

    [Fact]
    public void Assignment_rules_must_name_an_existing_task_step()
    {
        TaskStep Task(string id, TaskAssignment? assignment) => new()
        {
            Id = id, Title = L("T", "م"), Queue = "officer", Assignment = assignment,
            Outcomes = [new TaskStepOutcome { Code = "Done", Label = L("Done", "تم"), Next = "done" }],
        };
        ProcessDefinition With(TaskAssignment assignment) => new()
        {
            Id = "assign",
            Name = L("Assign", "إسناد"),
            Start = "a",
            Steps = [Task("a", null) with { Outcomes = [new TaskStepOutcome { Code = "Done", Label = L("Done", "تم"), Next = "b" }] }, Task("b", assignment),
                     new StatusStep { Id = "done", Status = "Approved" }],
        };

        Assert.True(Validate(With(new TaskAssignment { Rule = AssignmentRule.SameOfficerAs, Step = "a" })).IsValid);
        Assert.True(Validate(With(new TaskAssignment { Rule = AssignmentRule.LeaderOf, Step = "b" })).IsValid); // its own step (e.g. after a loop)
        AssertError(Validate(With(new TaskAssignment { Rule = AssignmentRule.SameOfficerAs })), "task-assignment-step-missing", "b");
        AssertError(Validate(With(new TaskAssignment { Rule = AssignmentRule.SameOfficerAs, Step = "done" })), "task-assignment-step-invalid", "b");
        AssertError(Validate(With(new TaskAssignment { Rule = AssignmentRule.LeaderOf, Step = "nowhere" })), "task-assignment-step-invalid", "b");
    }

    // ---- conditions on form data and earlier decisions

    [Fact]
    public void Field_and_task_outcome_conditions_are_validated()
    {
        ProcessDefinition With(params ProcessCondition[] conditions) => new()
        {
            Id = "cond",
            Name = L("Cond", "شرط"),
            Start = "review",
            Steps =
            [
                new TaskStep { Id = "review", Title = L("R", "م"), Queue = "officer", Outcomes = [new TaskStepOutcome { Code = "Approve", Label = L("A", "م"), Next = "check" }] },
                new ConditionStep { Id = "check", Conditions = conditions, Match = ConditionMatch.Any, Then = "yes", Else = "no" },
                new StatusStep { Id = "yes", Status = "Approved" },
                new StatusStep { Id = "no", Status = "Rejected" },
            ],
        };

        Assert.True(Validate(With(
            new ProcessCondition("field", ConditionOperator.GreaterThan, "1") { Field = "renewal/years" },
            new ProcessCondition("taskOutcome", ConditionOperator.Equal, "Approve") { Step = "review" },
            new ProcessCondition("field", ConditionOperator.IsSet, null) { Field = "licence/number" })).IsValid);
        AssertError(Validate(With(new ProcessCondition("field", ConditionOperator.Equal, "x"))), "condition-field-invalid", "check");
        AssertError(Validate(With(new ProcessCondition("field", ConditionOperator.Equal, null) { Field = "a" })), "condition-value-missing", "check");
        AssertError(Validate(With(new ProcessCondition("taskOutcome", ConditionOperator.Equal, "Approve") { Step = "yes" })), "condition-step-invalid", "check");
        AssertError(Validate(With(new ProcessCondition("taskOutcome", ConditionOperator.GreaterThan, "Approve") { Step = "review" })), "condition-operator-invalid", "check");
        AssertError(Validate(With()), "condition-missing", "check");
    }

    // ---- parallel blocks

    private static ProcessDefinition ParallelProcess(Func<List<ProcessStep>, List<ProcessStep>>? change = null, JoinStep? join = null)
    {
        var steps = new List<ProcessStep>
        {
            new ParallelStep { Id = "split", Join = "merge", Branches = [new ParallelBranch { Id = "a", Next = "task-a" }, new ParallelBranch { Id = "b", Next = "task-b" }] },
            TaskOf("task-a", ("Approve", "merge"), ("Reject", "merge")),
            TaskOf("task-b", ("Approve", "merge"), ("Reject", "merge")),
            join ?? new JoinStep { Id = "merge", Mode = JoinMode.Vote, ApproveOutcomes = ["Approve"], Approved = "approved", Rejected = "rejected" },
            new StatusStep { Id = "approved", Status = "Approved" },
            new StatusStep { Id = "rejected", Status = "Rejected" },
        };
        return new ProcessDefinition { Id = "par", Name = L("P", "P"), Start = "split", Steps = change?.Invoke(steps) ?? steps };
    }

    [Fact]
    public void A_valid_parallel_block_passes()
    {
        var result = Validate(ParallelProcess());
        Assert.True(result.IsValid, string.Join("\n", result.Issues));
    }

    [Fact]
    public void Parallel_join_must_exist_and_be_a_join() =>
        AssertError(Validate(ParallelProcess(s => [.. s.Select(x => x is ParallelStep p ? p with { Join = "approved" } : x)])), "parallel-join-missing", "split");

    [Fact]
    public void Every_branch_path_must_reach_the_join() =>
        AssertError(Validate(ParallelProcess(s => [.. s.Select(x => x.Id == "task-b" ? TaskOf("task-b", ("Approve", "merge"), ("Reject", null)) : x)])), "branch-must-join", "task-b");

    [Fact]
    public void Status_steps_cannot_run_inside_a_branch()
    {
        var process = ParallelProcess(s =>
        [
            .. s.Select(x => x.Id == "task-a" ? TaskOf("task-a", ("Approve", "inside"), ("Reject", "merge")) : x),
            new StatusStep { Id = "inside", Status = "UnderReview", Next = "merge" },
        ]);
        AssertError(Validate(process), "branch-step-not-allowed", "inside");
    }

    [Fact]
    public void Branches_cannot_be_entered_from_outside() =>
        AssertError(Validate(ParallelProcess(s => [.. s.Select(x => x.Id == "rejected" ? new StatusStep { Id = "rejected", Status = "Rejected", Next = "task-a" } : x)])), "branch-entered-from-outside");

    [Fact]
    public void Join_rules_are_checked()
    {
        AssertError(Validate(ParallelProcess(join: new JoinStep { Id = "merge", Mode = JoinMode.Count, Count = 5, Next = "approved" }, change: s => [.. s.Where(x => x.Id != "rejected")])), "join-count-invalid", "merge");
        AssertError(Validate(ParallelProcess(join: new JoinStep { Id = "merge", Mode = JoinMode.Vote, ApproveOutcomes = ["Accept"], Approved = "approved", Rejected = "rejected" })), "join-approve-outcome-unknown", "merge");
        AssertError(Validate(ParallelProcess(join: new JoinStep { Id = "merge", Mode = JoinMode.Vote, ApproveOutcomes = ["Approve"], Required = 3, Approved = "approved", Rejected = "rejected" })), "join-required-invalid", "merge");
    }

    [Fact]
    public void Parallel_and_join_round_trip_as_json()
    {
        var json = ProcessJson.Serialize(ParallelProcess());
        Assert.Contains("\"type\":\"parallel\"", json);
        Assert.Contains("\"mode\":\"vote\"", json);
        Assert.Equal(json, ProcessJson.Serialize(ProcessJson.Deserialize(json)));
    }

    // ---- the process's own statuses

    [Fact]
    public void A_status_step_can_set_one_of_the_process_statuses()
    {
        var process = Replace(Sample() with { Statuses = [new ProcessStatusDefinition { Code = "initial-check", Stage = "UnderReview", InternalName = L("Initial check", "الفحص الأولي"), ExternalName = L("We are checking your application", "نراجع طلبك") }] }, "under-review", s => ((StatusStep)s) with { StatusCode = "initial-check" });

        Assert.True(Validate(process).IsValid, string.Join("\n", Validate(process).Issues));
        Assert.Contains("\"statuses\"", ProcessJson.Serialize(process));
    }

    [Fact]
    public void A_status_step_must_name_a_defined_status_of_its_own_stage()
    {
        AssertError(Validate(Replace(Sample(), "under-review", s => ((StatusStep)s) with { StatusCode = "nope" })), "status-code-missing", "under-review");

        var approvedStatus = Sample() with { Statuses = [new ProcessStatusDefinition { Code = "initial-check", Stage = "UnderReview", InternalName = L("Initial check", "الفحص الأولي"), ExternalName = L("We are checking your application", "نراجع طلبك") } with { Stage = "Approved" }] };
        AssertError(Validate(Replace(approvedStatus, "under-review", s => ((StatusStep)s) with { StatusCode = "initial-check" })), "status-stage-mismatch", "under-review");
    }

    [Fact]
    public void Process_statuses_need_a_unique_code_a_settable_stage_and_both_names()
    {
        var status = new ProcessStatusDefinition { Code = "initial-check", Stage = "UnderReview", InternalName = L("Initial check", "الفحص الأولي"), ExternalName = L("We are checking your application", "نراجع طلبك") };
        var result = Validate(Sample() with { Statuses = [status, status, status with { Code = "Bad Code", Stage = "Submitted", ExternalName = L("", "") }] });

        AssertError(result, "status-code-duplicate");
        AssertError(result, "status-code-invalid");
        AssertError(result, "status-stage-invalid");
        AssertError(result, "text-required");
    }

    [Fact]
    public void The_previous_owners_role_belongs_to_transfer_steps_only()
    {
        ProcessDefinition With(RegistryAction action, string? role) => new()
        {
            Id = "transfer",
            Name = LocalizedText.Of(("en", "Transfer"), ("ar", "نقل")),
            Start = "change",
            Steps = [new RegistryStep { Id = "change", Action = action, PreviousOwnerRole = role, Next = "done" }, new StatusStep { Id = "done", Status = "Approved" }],
        };
        bool Flagged(ProcessDefinition d) => Validate(d).Issues.Any(i => i.Code == "registry-previous-owner-role-invalid");

        Assert.False(Flagged(With(RegistryAction.TransferOwnership, "partner")));
        Assert.False(Flagged(With(RegistryAction.TransferOwnership, null)));
        Assert.True(Flagged(With(RegistryAction.TransferOwnership, "Not a code!")));
        Assert.True(Flagged(With(RegistryAction.AddRepresentative, "partner")));
    }
}
