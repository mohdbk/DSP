using System.Text.Json.Nodes;
using Dsp.Applications.Domain.Applications;
using Dsp.Platform.Domain;
using Dsp.Platform.Domain.Conditions;
using Dsp.Platform.Domain.Localization;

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
        var errors = new FieldErrors();
        var messages = new List<string>();
        foreach (var index in failed)
        {
            var rule = rules[index];
            var text = rule.Message.Get(RequestLanguage.Current, "en") is { Length: > 0 } picked ? picked : rule.Message.Values.Values.FirstOrDefault();
            var message = text is { Length: > 0 } ? Message.Plain(text) : Message.Of("application.ruleFailed", "This application does not meet the service's terms.");
            messages.Add(message.Format());
            foreach (var field in rule.Conditions.Select(c => c.Field).Distinct(StringComparer.Ordinal))
            {
                errors.Add(field, message);
            }
        }

        return errors.ToError(ErrorCode, Message.Plain(string.Join(" ", messages))) with
        {
            Extensions = new Dictionary<string, object?> { ["failedRules"] = failed },
        };
    }
}
