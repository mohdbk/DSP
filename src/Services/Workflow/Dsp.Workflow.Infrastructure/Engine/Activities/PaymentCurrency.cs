using Dsp.Platform.Application.Abstractions;
using Elsa.Extensions;
using Dsp.Workflow.Application.Abstractions;
using Dsp.Workflow.Infrastructure.Engine;
using Elsa.Workflows;

namespace Dsp.Workflow.Infrastructure.Engine.Activities;

/// <summary>The currency of a payment request: the activity's input, else the service's, else the default currency.</summary>
internal static class PaymentCurrency
{
    public static async Task<string> ResolveAsync(ActivityExecutionContext context, string? input)
    {
        if (!string.IsNullOrWhiteSpace(input))
        {
            return input.Trim().ToUpperInvariant();
        }

        if (WorkflowInputs.Get(context, WorkflowInputKeys.Currency) is { Length: > 0 } service)
        {
            return service;
        }

        var settings = await context.GetRequiredService<ICurrencies>().GetAsync(context.CancellationToken);
        return settings?.Default is { Length: > 0 } fallback
            ? fallback
            : throw new InvalidOperationException("No currency: the service names none and the default currency could not be read.");
    }
}
