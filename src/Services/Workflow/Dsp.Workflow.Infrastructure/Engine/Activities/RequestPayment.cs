using System.Globalization;
using Dsp.Contracts.Workflow;
using Dsp.Workflow.Application.Abstractions;
using Elsa.Workflows;
using Elsa.Workflows.Attributes;
using Elsa.Workflows.Models;

namespace Dsp.Workflow.Infrastructure.Engine.Activities;

[Activity("Dsp", "DSP", "Asks the Payments service to create a payment request for the applicant.", DisplayName = "Request payment")]
public class RequestPayment : CodeActivity
{
    [Input(Description = "Amount to charge. Defaults to the service fee the citizen applied under.")]
    public Input<decimal?> Amount { get; set; } = default!;

    [Input(Description = "ISO currency code. Defaults to the service currency.")]
    public Input<string?> Currency { get; set; } = default!;

    protected override async ValueTask ExecuteAsync(ActivityExecutionContext context)
    {
        var amount = context.Get(Amount)
            ?? decimal.Parse(WorkflowInputs.Get(context, WorkflowInputKeys.Fee) ?? "0", NumberStyles.Number, CultureInfo.InvariantCulture);
        var currency = context.Get(Currency) is { Length: > 0 } c ? c : WorkflowInputs.Get(context, WorkflowInputKeys.Currency) ?? "AED";

        if (amount <= 0)
        {
            return; // nothing to pay; a following "Wait for payment" would never resume, so design workflows with a fee check
        }

        await ActivityMessaging.PublishAsync(context, PaymentRequests.Create(context, amount, currency));
    }
}

/// <summary>Builds the payment request for the running application (used by every activity that asks for payment).</summary>
internal static class PaymentRequests
{
    public static RequestApplicationPayment Create(ActivityExecutionContext context, decimal amount, string currency) =>
        new(WorkflowInputs.ApplicationId(context),
            WorkflowInputs.Required(context, WorkflowInputKeys.ReferenceNumber),
            WorkflowInputs.Required(context, WorkflowInputKeys.ApplicantUserId),
            amount,
            currency,
            DateTimeOffset.UtcNow)
        {
            // An organisation's application: its representatives authorised for the service may pay.
            OrganizationId = Guid.TryParse(WorkflowInputs.Get(context, WorkflowInputKeys.OrganizationId), out var org) ? org : null,
            ServiceCode = WorkflowInputs.Get(context, WorkflowInputKeys.ServiceCode),
        };
}
