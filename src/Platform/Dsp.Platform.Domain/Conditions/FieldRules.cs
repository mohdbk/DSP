using System.Text.Json;
using System.Text.Json.Nodes;
using Dsp.Platform.Domain.Localization;

namespace Dsp.Platform.Domain.Conditions;

/// <summary>One test of a form field, e.g. <c>renewal/years greaterThanOrEqual 1</c>.</summary>
public sealed record FieldCondition(string Field, ConditionOperator Operator, string? Value = null)
{
    public bool Holds(JsonNode? data) => ConditionEvaluator.Evaluate(ConditionData.ValueAt(data, Field), Operator, Value);
}

/// <summary>
/// A term an application must meet before it can be submitted (a service's <c>application.rules</c>): its conditions,
/// combined by <see cref="Match"/>, must hold; otherwise the citizen sees <see cref="Message"/>.
/// </summary>
public sealed record FieldRule(IReadOnlyList<FieldCondition> Conditions, LocalizedText Message, ConditionMatch Match = ConditionMatch.All)
{
    public bool Holds(JsonNode? data) => ConditionEvaluator.Combine(Conditions.Select(c => c.Holds(data)), Match);
}

public static class FieldRules
{
    public const int MaxRules = 20;
    public const int MaxConditions = 10;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>Reads rules stored as JSON (an array); empty for null, empty or "[]".</summary>
    public static IReadOnlyList<FieldRule> Parse(string? json) =>
        string.IsNullOrWhiteSpace(json) ? [] : JsonSerializer.Deserialize<List<FieldRule>>(json, Json) ?? [];

    /// <summary>Reads rules from a JSON node (an array); empty when absent.</summary>
    public static IReadOnlyList<FieldRule> Parse(JsonNode? node) => node is JsonArray ? node.Deserialize<List<FieldRule>>(Json) ?? [] : [];

    /// <summary>The positions of the rules <paramref name="data"/> does not meet.</summary>
    public static IReadOnlyList<int> Failed(IReadOnlyList<FieldRule> rules, JsonNode? data) =>
        [.. rules.Select((rule, index) => (rule, index)).Where(r => !r.rule.Holds(data)).Select(r => r.index)];
}
