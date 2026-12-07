using Dsp.Platform.Domain;
using Dsp.Platform.Domain.Localization;
using Dsp.Workflow.Domain.Tasks;

namespace Dsp.Workflow.Domain.Tests;

public class HumanTaskTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 8, 0, 0, TimeSpan.Zero);

    private static LocalizedText L(string en, string ar) => LocalizedText.Of(("en", en), ("ar", ar));

    [Fact]
    public void Titles_and_outcome_labels_are_multi_language()
    {
        var task = HumanTask.Create(Guid.NewGuid(), Guid.NewGuid(), "R", L("s", "س"),
            LocalizedText.Of(("en", "Review"), ("ar", "مراجعة"), ("fr", "Examiner")), null, "officer",
            [new("Approve", LocalizedText.Of(("en", "Approve"), ("fr", "Approuver")), false)], "wf", Now, null).Value;

        Assert.Equal("Examiner", task.Title.Get("fr"));
        Assert.Equal("Approuver", task.Outcomes[0].Label.Get("fr"));
        Assert.Equal("Approve", task.Outcomes[0].Label.Get("ur", "en")); // falls back
    }

    [Fact]
    public void Title_is_required()
    {
        var task = HumanTask.Create(Guid.NewGuid(), Guid.NewGuid(), "R", L("s", "س"), LocalizedText.Empty, null, "officer",
            [new("Approve", L("A", "A"), false)], "wf", Now, null);

        Assert.True(task.IsFailure);
    }

    private static HumanTask NewTask(params TaskOutcome[] outcomes) =>
        HumanTask.Create(
            Guid.NewGuid(), Guid.NewGuid(), "DSP-2026-000001",
            LocalizedText.Of(("en", "Certificate Equivalency"), ("ar", "معادلة الشهادات")),
            LocalizedText.Of(("en", "Review application"), ("ar", "مراجعة الطلب")),
            null, "officer",
            outcomes.Length > 0 ? outcomes : [new("Approve", L("Approve", "موافقة"), false, "primary"), new("Reject", L("Reject", "رفض"), true, "danger")],
            "wf-1", Now, Now.AddHours(72)).Value;

    [Fact]
    public void Create_starts_open_and_raises_created_event()
    {
        var task = NewTask();

        Assert.Equal(HumanTaskStatus.Open, task.Status);
        Assert.Single(task.DomainEvents.OfType<HumanTaskCreatedDomainEvent>());
    }

    [Fact]
    public void Create_requires_queue_and_unique_outcomes()
    {
        var noQueue = HumanTask.Create(Guid.NewGuid(), Guid.NewGuid(), "R", L("s", "s"), L("t", "t"), null, " ",
            [new("Approve", L("A", "A"), false)], "wf", Now, null);
        var duplicate = HumanTask.Create(Guid.NewGuid(), Guid.NewGuid(), "R", L("s", "s"), L("t", "t"), null, "officer",
            [new("Approve", L("A", "A"), false), new("approve", L("A", "A"), false)], "wf", Now, null);
        var none = HumanTask.Create(Guid.NewGuid(), Guid.NewGuid(), "R", L("s", "s"), L("t", "t"), null, "officer", [], "wf", Now, null);

        Assert.True(noQueue.IsFailure);
        Assert.True(duplicate.IsFailure);
        Assert.True(none.IsFailure);
    }

    [Fact]
    public void Claim_assigns_task_and_is_idempotent_for_same_officer()
    {
        var task = NewTask();

        Assert.True(task.Claim("officer-1", LocalizedText.Of(("en", "Officer One"))).IsSuccess);
        Assert.True(task.Claim("officer-1", LocalizedText.Of(("en", "Officer One"))).IsSuccess);
        Assert.Equal(HumanTaskStatus.Claimed, task.Status);
        Assert.Equal("officer-1", task.AssigneeId);
    }

    [Fact]
    public void Claim_by_another_officer_fails()
    {
        var task = NewTask();
        task.Claim("officer-1", LocalizedText.Of(("en", "Officer One")));

        var result = task.Claim("officer-2", LocalizedText.Of(("en", "Officer Two")));

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Conflict, result.Error.Type);
    }

    [Fact]
    public void Only_assignee_can_complete()
    {
        var task = NewTask();
        task.Claim("officer-1", LocalizedText.Of(("en", "Officer One")));

        var result = task.Complete("officer-2", "Approve", null, Now);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Forbidden, result.Error.Type);
    }

    [Fact]
    public void Complete_requires_claim_first()
    {
        var task = NewTask();

        Assert.Equal(HumanTaskErrors.NotClaimed, task.Complete("officer-1", "Approve", null, Now).Error);
    }

    [Fact]
    public void Complete_rejects_unknown_outcome()
    {
        var task = NewTask();
        task.Claim("officer-1", LocalizedText.Of(("en", "Officer One")));

        var result = task.Complete("officer-1", "Escalate", null, Now);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        Assert.Equal(HumanTaskStatus.Claimed, task.Status);
    }

    [Fact]
    public void Complete_requires_note_when_outcome_demands_it()
    {
        var task = NewTask();
        task.Claim("officer-1", LocalizedText.Of(("en", "Officer One")));

        var result = task.Complete("officer-1", "Reject", "   ", Now);

        Assert.True(result.IsFailure);
        Assert.Contains("note", result.Error.Details!.Keys);
    }

    [Fact]
    public void Complete_records_decision_and_raises_completed_event()
    {
        var task = NewTask();
        task.Claim("officer-1", LocalizedText.Of(("en", "Officer One")));
        task.ClearDomainEvents();

        var result = task.Complete("officer-1", "reject", "  Missing attestation  ", Now);

        Assert.True(result.IsSuccess);
        Assert.Equal(HumanTaskStatus.Completed, task.Status);
        Assert.Equal("Reject", task.Outcome); // normalised to the defined code
        Assert.Equal("Missing attestation", task.Note);
        Assert.Equal("officer-1", task.CompletedBy);
        Assert.Single(task.DomainEvents.OfType<HumanTaskCompletedDomainEvent>());
    }

    [Fact]
    public void Release_returns_task_to_queue_only_for_assignee_unless_forced()
    {
        var task = NewTask();
        task.Claim("officer-1", LocalizedText.Of(("en", "Officer One")));

        Assert.Equal(HumanTaskErrors.NotAssignee, task.Release("officer-2").Error);
        Assert.True(task.Release("supervisor", force: true).IsSuccess);
        Assert.Equal(HumanTaskStatus.Open, task.Status);
        Assert.Null(task.AssigneeId);
    }

    [Fact]
    public void Assign_moves_task_to_named_officer()
    {
        var task = NewTask();
        task.Claim("officer-1", LocalizedText.Of(("en", "Officer One")));

        Assert.True(task.Assign("officer-2", LocalizedText.Of(("en", "Officer Two"))).IsSuccess);
        Assert.Equal("officer-2", task.AssigneeId);
        Assert.True(task.Complete("officer-2", "Approve", null, Now).IsSuccess);
    }

    [Fact]
    public void Cancel_closes_open_tasks_but_not_completed_ones()
    {
        var open = NewTask();
        var done = NewTask();
        done.Claim("officer-1", LocalizedText.Of(("en", "Officer One")));
        done.Complete("officer-1", "Approve", null, Now);

        open.Cancel(Now);
        done.Cancel(Now);

        Assert.Equal(HumanTaskStatus.Cancelled, open.Status);
        Assert.Equal(HumanTaskStatus.Completed, done.Status);
        Assert.True(open.Claim("officer-1", LocalizedText.Of(("en", "Officer One"))).IsFailure);
    }

    [Fact]
    public void IsWorkableBy_matches_queue_role()
    {
        var task = NewTask();

        Assert.True(task.IsWorkableBy(new HashSet<string> { "officer" }));
        Assert.False(task.IsWorkableBy(new HashSet<string> { "supervisor" }));
    }

    private static HumanTask ReasonTask() => NewTask(
        new("Reject", L("Reject", "رفض"), false, "danger", ReasonList: "rejection-reasons", ReasonsRequired: true),
        new("Return", L("Return", "إعادة"), true, "secondary", ReasonList: "correction-reasons", SelectFields: true),
        new("Approve", L("Approve", "موافقة"), false, "primary"));

    [Fact]
    public void Complete_requires_a_reason_when_the_outcome_demands_it()
    {
        var task = ReasonTask();
        task.Claim("officer-1", LocalizedText.Of(("en", "Officer One")));

        var result = task.Complete("officer-1", "Reject", null, Now);

        Assert.True(result.IsFailure);
        Assert.Contains("reasons", result.Error.Details!.Keys);
    }

    [Fact]
    public void Complete_records_reasons_and_fields_to_correct()
    {
        var task = ReasonTask();
        task.Claim("officer-1", LocalizedText.Of(("en", "Officer One")));

        var result = task.Complete("officer-1", "Return", "See the passport page", Now,
            [new TaskReason("unclear-document", L("A document is unclear", "مستند غير واضح"))], ["passport", "passport", " contact "]);

        Assert.True(result.IsSuccess);
        Assert.Equal("unclear-document", Assert.Single(task.Reasons).Code);
        Assert.Equal(["passport", "contact"], task.CorrectionFields);
    }

    [Fact]
    public void Complete_refuses_reasons_and_fields_the_outcome_does_not_take()
    {
        var task = ReasonTask();
        task.Claim("officer-1", LocalizedText.Of(("en", "Officer One")));

        Assert.Contains("reasons", task.Complete("officer-1", "Approve", null, Now, [new TaskReason("x", L("x", "x"))]).Error.Details!.Keys);
        Assert.Contains("fields", task.Complete("officer-1", "Reject", null, Now, [new TaskReason("x", L("x", "x"))], ["passport"]).Error.Details!.Keys);
    }
}
