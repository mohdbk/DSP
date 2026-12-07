using Dsp.Applications.Domain.Applications;
using Dsp.Platform.Domain.Localization;

namespace Dsp.Applications.Domain.Tests;

public sealed class ServiceApplicationTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 9, 0, 0, TimeSpan.FromHours(4));
    private static readonly Applicant Citizen = new("citizen-1", LocalizedText.Of(("en", "Ahmed Ali"), ("ar", "أحمد علي")), "784-1990-1234567-1", "a@example.ae");

    private const string Schema = """
        { "type": "object", "properties": {
            "student": { "type": "object", "properties": { "fullName": { "type": "string" } } },
            "siblings": { "type": "array", "items": { "type": "object", "properties": { "name": { "type": "string" }, "secret": { "type": "string", "x-dsp-searchable": false } } } },
            "notes": { "type": "string", "x-dsp-searchable": false } } }
        """;

    private static ServiceSnapshot Service(decimal fee = 150, bool active = true) =>
        new(Guid.NewGuid(), 3, "CERT", LocalizedText.Of(("en", "Certificate"), ("ar", "شهادة")), fee, "AED", active, "dsp-default-approval", Schema, "{}", "[]");

    private static ServiceApplication Submit(decimal fee = 150, string data = """{"student":{"fullName":"أحمد"}}""") =>
        ServiceApplication.Submit("DSP-2026-000001", Service(fee), Citizen, data, Now).Value;

    [Fact]
    public void Submit_starts_in_Submitted_with_a_first_data_revision_and_raises_event()
    {
        var application = Submit();

        Assert.Equal(ApplicationStatus.Submitted, application.Status);
        Assert.Equal(PaymentStatus.Pending, application.PaymentStatus);
        Assert.Single(application.Revisions);
        Assert.Single(application.History);
        Assert.Contains(application.DomainEvents, e => e is ApplicationSubmittedDomainEvent);
    }

    [Fact]
    public void Free_service_needs_no_payment()
    {
        Assert.Equal(PaymentStatus.NotRequired, Submit(fee: 0).PaymentStatus);
    }

    [Fact]
    public void Inactive_service_rejects_submission()
    {
        var result = ServiceApplication.Submit("R", Service(active: false), Citizen, "{}", Now);
        Assert.True(result.IsFailure);
        Assert.Equal(ApplicationErrors.ServiceInactive, result.Error);
    }

    [Fact]
    public void Workflow_status_changes_are_recorded_and_raise_events()
    {
        var application = Submit();
        application.ClearDomainEvents();

        Assert.True(application.SetStatus(ApplicationStatus.UnderReview, null, "workflow", Now).IsSuccess);

        Assert.Equal(ApplicationStatus.UnderReview, application.Status);
        Assert.Equal(2, application.History.Count);
        Assert.Single(application.DomainEvents.OfType<ApplicationStatusChangedDomainEvent>());
    }

    [Fact]
    public void Repeating_the_same_status_is_idempotent()
    {
        var application = Submit();
        application.SetStatus(ApplicationStatus.UnderReview, null, "workflow", Now);
        application.ClearDomainEvents();

        Assert.True(application.SetStatus(ApplicationStatus.UnderReview, null, "workflow", Now).IsSuccess);
        Assert.Empty(application.DomainEvents);
    }

    [Theory]
    [InlineData(ApplicationStatus.Approved)]
    [InlineData(ApplicationStatus.Rejected)]
    public void Closed_applications_cannot_change(ApplicationStatus final)
    {
        var application = Submit();
        application.SetStatus(final, null, "officer", Now);

        Assert.True(application.SetStatus(ApplicationStatus.UnderReview, null, "workflow", Now).IsFailure);
        Assert.True(application.Cancel(Now).IsFailure);
    }

    [Fact]
    public void Returned_application_can_be_resubmitted_with_new_data_revision()
    {
        var application = Submit();
        application.SetStatus(ApplicationStatus.ReturnedForCorrection, "Upload a clearer passport copy", "officer", Now);

        Assert.Equal(RequiredAction.Correct, application.ActionRequired?.Type);
        Assert.True(application.Resubmit("""{"student":{"fullName":"أحمد علي"}}""", Now.AddDays(1)).IsSuccess);

        Assert.Equal(ApplicationStatus.Submitted, application.Status);
        Assert.Equal(2, application.Revisions.Count);
        Assert.Contains(application.DomainEvents, e => e is ApplicationResubmittedDomainEvent);
    }

    [Fact]
    public void Resubmit_is_only_allowed_when_returned()
    {
        Assert.True(Submit().Resubmit("{}", Now).IsFailure);
    }

    [Fact]
    public void Pay_action_appears_once_payment_is_attached()
    {
        var application = Submit();
        application.SetStatus(ApplicationStatus.PendingPayment, null, "workflow", Now);
        Assert.Null(application.ActionRequired);

        application.AttachPayment(Guid.NewGuid(), 150, Now);
        Assert.Equal(RequiredAction.Pay, application.ActionRequired?.Type);

        application.ConfirmPayment(application.PaymentId!.Value, Now);
        Assert.Null(application.ActionRequired);
        Assert.Equal(PaymentStatus.Paid, application.PaymentStatus);
    }

    [Fact]
    public void Applications_record_the_organisation_and_item_they_are_for()
    {
        var org = new OnBehalfOf(Guid.NewGuid(), 3, LocalizedText.Of(("en", "Acme")));
        var item = new SubjectItem(Guid.NewGuid(), "TL-2026-000001", "trade-licence");
        var application = ServiceApplication.Submit("DSP-2026-000009", Service(0), Citizen, "{}", Now, org, item).Value;

        Assert.Equal(org, application.OnBehalfOf);
        Assert.Equal(item, application.SubjectItem);
        Assert.True(application.IsOwnedBy(Citizen.UserId)); // the representative who applied still owns it
        Assert.Null(Submit().OnBehalfOf);
    }

    [Fact]
    public void Return_for_correction_carries_reasons_and_the_fields_to_correct()
    {
        var application = Submit(data: """{"student":{"fullName":"أحمد"},"school":{"name":"A"}}""");
        var reason = new StatusReason("unclear-document", LocalizedText.Of(("en", "A document is unclear"), ("ar", "مستند غير واضح")));

        application.SetStatus(ApplicationStatus.ReturnedForCorrection, null, "officer", Now, [reason], ["school"]);

        Assert.Equal(["school"], application.ActionRequired!.Fields);
        Assert.Equal("unclear-document", Assert.Single(application.ActionRequired.Reasons).Code);
        Assert.Equal("unclear-document", Assert.Single(application.History[^1].Reasons!).Code);
    }

    [Fact]
    public void Resubmit_refuses_changes_outside_the_parts_returned_for_correction()
    {
        var application = Submit(data: """{"student":{"fullName":"أحمد"},"school":{"name":"A"}}""");
        application.SetStatus(ApplicationStatus.ReturnedForCorrection, null, "officer", Now, null, ["school"]);

        var outside = application.Resubmit("""{"student":{"fullName":"علي"},"school":{"name":"B"}}""", Now);
        Assert.True(outside.IsFailure);

        Assert.True(application.Resubmit("""{"student":{"fullName":"أحمد"},"school":{"name":"B"}}""", Now).IsSuccess);
        Assert.Empty(application.CorrectionFields);
        Assert.Empty(application.LastReasons);
    }

    [Fact]
    public void Fields_to_correct_only_apply_to_a_return_for_correction()
    {
        var application = Submit();
        application.SetStatus(ApplicationStatus.Rejected, null, "officer", Now, null, ["student"]);
        Assert.Empty(application.CorrectionFields);
    }

    private static readonly StatusLabel Inspection = new("awaiting-inspection",
        LocalizedText.Of(("en", "Awaiting site inspection"), ("ar", "بانتظار الكشف الميداني")),
        LocalizedText.Of(("en", "An inspector will visit"), ("ar", "سيزوركم مفتش")));

    [Fact]
    public void A_process_status_names_the_stage_until_the_next_change()
    {
        var application = Submit();

        application.SetStatus(ApplicationStatus.UnderReview, null, "workflow", Now);
        application.SetStatus(ApplicationStatus.UnderReview, null, "workflow", Now.AddHours(1), label: Inspection);

        Assert.Equal("awaiting-inspection", application.StatusLabel?.Code); // same stage, new name: not swallowed as a repeat
        Assert.Equal("awaiting-inspection", application.History[^1].Label?.Code);

        application.SetStatus(ApplicationStatus.Approved, null, "workflow", Now.AddHours(2));
        Assert.Null(application.StatusLabel);
    }
}
