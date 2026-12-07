using Dsp.Workflow.Application.Workflows;
using Dsp.Workflow.Infrastructure.Engine.Activities;
using Elsa.Workflows;
using Elsa.Workflows.Activities;
using Elsa.Workflows.Models;

namespace Dsp.Workflow.Infrastructure.Engine.Workflows;

/// <summary>
/// Platform default for services that don't name their own workflow:
/// <code>
/// fee &gt; 0 ? PendingPayment → request payment → wait for payment : (skip)
/// UnderReview
/// loop: officer review task
///   Approve             → Approved                      (end)
///   Reject (note)       → Rejected                      (end)
///   ReturnForCorrection → ReturnedForCorrection → wait for resubmission → UnderReview → review again
/// </code>
/// The citizen is notified by the Notifications service on every status change, so no explicit notification steps here.
/// Code-first (read-only in the Studio); new workflows are designed in the Service Studio.
/// </summary>
public sealed class DefaultApprovalWorkflow : WorkflowBase
{
    private const string ReviewOutcomes = """
        [
          {"code":"Approve","label":{"ar":"موافقة","en":"Approve"},"requiresNote":false,"style":"primary"},
          {"code":"Reject","label":{"ar":"رفض","en":"Reject"},"requiresNote":true,"style":"danger"},
          {"code":"ReturnForCorrection","label":{"ar":"إعادة للتعديل","en":"Return for correction"},"requiresNote":true,"style":"secondary"}
        ]
        """;

    protected override void Build(IWorkflowBuilder builder)
    {
        builder.WithDefinitionId(DefaultWorkflows.Approval);
        builder.Name = "DSP default approval";
        builder.Description = "Payment when a fee is due, then officer review with approve / reject / return for correction.";

        var outcome = builder.WithVariable<string>("ReviewOutcome", string.Empty);
        var note = builder.WithVariable<string>("ReviewNote", string.Empty);
        var decided = builder.WithVariable<bool>("Decided", false);

        builder.Root = new Sequence
        {
            Activities =
            {
                new If(ctx => WorkflowInputs.Fee(ctx) > 0)
                {
                    Then = new Sequence
                    {
                        Activities =
                        {
                            Status("PendingPayment"),
                            new RequestPayment(),
                            new WaitForPayment(),
                        },
                    },
                },
                Status("UnderReview"),
                new While(ctx => !decided.Get(ctx), new Sequence
                {
                    Activities =
                    {
                        new HumanTask
                        {
                            Title = new("""{"ar":"مراجعة الطلب","en":"Review application"}"""),
                            Instructions = new("""{"ar":"تحقق من بيانات الطلب والمستندات ثم اتخذ القرار.","en":"Check the application data and documents, then decide."}"""),
                            Queue = new("officer"),
                            Outcomes = new(new List<string> { "Approve", "Reject", "ReturnForCorrection" }),
                            OutcomeDetails = new(ReviewOutcomes),
                            DueInHours = new(72),
                            Outcome = new(outcome),
                            Note = new(note),
                        },
                        new Switch
                        {
                            Cases =
                            {
                                new SwitchCase("Approve", ctx => outcome.Get(ctx) == "Approve", new Sequence
                                {
                                    Activities =
                                    {
                                        Status("Approved", note),
                                        new SetVariable<bool>(decided, true),
                                    },
                                }),
                                new SwitchCase("Reject", ctx => outcome.Get(ctx) == "Reject", new Sequence
                                {
                                    Activities =
                                    {
                                        Status("Rejected", note),
                                        new SetVariable<bool>(decided, true),
                                    },
                                }),
                                new SwitchCase("ReturnForCorrection", ctx => outcome.Get(ctx) == "ReturnForCorrection", new Sequence
                                {
                                    Activities =
                                    {
                                        Status("ReturnedForCorrection", note),
                                        new WaitForResubmission(),
                                        Status("UnderReview"),
                                    },
                                }),
                            },
                        },
                    },
                }),
            },
        };
    }

    private static SetApplicationStatus Status(string status, Elsa.Workflows.Memory.Variable<string>? note = null) => new()
    {
        Status = new(status),
        Note = note is null ? new((string?)null) : new(ctx => note.Get(ctx)),
    };

}
