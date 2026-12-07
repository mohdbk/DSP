using System.Globalization;

namespace Dsp.Platform.Domain.Conditions;

/// <summary>A value a condition tests: a single value (as text) or a list of values; both null when missing.</summary>
public sealed record ConditionValue(string? Text, IReadOnlyList<string>? Items = null)
{
    public static readonly ConditionValue Missing = new((string?)null); // explicit type: "new(null)" would pick the record copy constructor

    public bool IsSet => !string.IsNullOrWhiteSpace(Text) || Items is { Count: > 0 };
}

/// <summary>
/// Evaluates one condition. Values are compared by what they look like: both numbers → numerically; both dates
/// (yyyy-MM-dd) → by date; otherwise as text (equal/notEqual case-insensitive; ordering by ordinal text). Lists support
/// contains, is set and is not set; a missing value is never equal to, greater or less than anything.
/// </summary>
public static class ConditionEvaluator
{
    public static bool Evaluate(ConditionValue actual, ConditionOperator op, string? expected)
    {
        switch (op)
        {
            case ConditionOperator.IsSet:
                return actual.IsSet;
            case ConditionOperator.IsNotSet:
                return !actual.IsSet;
            case ConditionOperator.Contains:
                return actual.Items is { } items
                    ? items.Contains(expected?.Trim() ?? string.Empty, StringComparer.OrdinalIgnoreCase)
                    : actual.Text is { } text && expected is { Length: > 0 } && text.Contains(expected.Trim(), StringComparison.OrdinalIgnoreCase);
        }

        if (actual.Text is not { } a)
        {
            return op == ConditionOperator.NotEqual && actual.Items is null && !string.IsNullOrEmpty(expected);
        }

        var b = expected?.Trim() ?? string.Empty;
        int comparison;
        if (decimal.TryParse(a, NumberStyles.Number, CultureInfo.InvariantCulture, out var x) && decimal.TryParse(b, NumberStyles.Number, CultureInfo.InvariantCulture, out var y))
        {
            comparison = x.CompareTo(y);
        }
        else if (DateOnly.TryParseExact(a, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d1)
            && DateOnly.TryParseExact(b, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d2))
        {
            comparison = d1.CompareTo(d2);
        }
        else if (op is ConditionOperator.Equal or ConditionOperator.NotEqual)
        {
            var equal = string.Equals(a.Trim(), b, StringComparison.OrdinalIgnoreCase);
            return op == ConditionOperator.Equal ? equal : !equal;
        }
        else
        {
            comparison = string.CompareOrdinal(a.Trim(), b);
        }

        return op switch
        {
            ConditionOperator.Equal => comparison == 0,
            ConditionOperator.NotEqual => comparison != 0,
            ConditionOperator.GreaterThan => comparison > 0,
            ConditionOperator.GreaterThanOrEqual => comparison >= 0,
            ConditionOperator.LessThan => comparison < 0,
            ConditionOperator.LessThanOrEqual => comparison <= 0,
            _ => false,
        };
    }

    /// <summary>Combines several results: all must hold, or any one.</summary>
    public static bool Combine(IEnumerable<bool> results, ConditionMatch match) =>
        match == ConditionMatch.Any ? results.Any(r => r) : results.All(r => r);
}
