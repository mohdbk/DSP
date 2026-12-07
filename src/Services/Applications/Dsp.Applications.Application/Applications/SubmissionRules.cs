using System.Text.Json.Nodes;
using Dsp.Applications.Domain.Applications;
using Dsp.Platform.Domain;
using Dsp.Platform.Domain.Conditions;

namespace Dsp.Applications.Application.Applications;

/// <summary>
/// The service's terms (<c>application.rules</c>), checked when an application is submitted or resubmitted so an
/// application that cannot be accepted is stopped at once instead of being rejected after review.
/// </summary>
internal static class SubmissionRules
{
    public const string ErrorCode = "Applications.RulesNotMet";

    /// <summary>Null when every rule holds; otherwise a validation error naming the failed rules.</summary>
    public static Error? Check(ServiceSnapshot service, string dataJson)
    {
        var rules = FieldRules.Parse(service.RulesJson);
        if (rules.Count == 0)
        {
            return null;
        }

        var failed = FieldRules.Failed(rules, JsonNode.Parse(dataJson));
        if (failed.Count == 0)
        {
            return null;
        }

        // Messages are written by the service owner in each language; the client shows them in the reader's language
        // from "failedRules" (indices into the service's rules). The texts here are a fallback.
        var details = new Dictionary<string, string[]>(StringComparer.Ordinal);
        var messages = new List<string>();
        foreach (var index in failed)
        {
            var rule = rules[index];
            var message = rule.Message.Get("en") is { Length: > 0 } en ? en : rule.Message.Values.Values.FirstOrDefault() ?? "This application does not meet the service's terms.";
            messages.Add(message);
            foreach (var field in rule.Conditions.Select(c => c.Field).Distinct(StringComparer.Ordinal))
            {
                details[field] = details.TryGetValue(field, out var existing) ? [.. existing, message] : [message];
            }
        }

        return Error.Validation(ErrorCode, string.Join(" ", messages), details) with
        {
            Extensions = new Dictionary<string, object?> { ["failedRules"] = failed },
        };
    }
}
