using System.Text.Json;
using Dsp.Platform.Domain.Localization;

namespace Dsp.Workflow.Infrastructure.Engine;

/// <summary>Parses a multi-language activity input: a JSON object { "&lt;language&gt;": "&lt;text&gt;" }, or plain text (default language).</summary>
internal static class LocalizedInput
{
    public static LocalizedText Parse(string? value, string defaultLanguage)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return LocalizedText.Empty;
        }

        var trimmed = value.Trim();
        if (trimmed.StartsWith('{'))
        {
            try
            {
                return LocalizedText.FromJson(trimmed);
            }
            catch (JsonException)
            {
                // fall through: treat as plain text
            }
        }

        return LocalizedText.Of((defaultLanguage, trimmed));
    }
}
