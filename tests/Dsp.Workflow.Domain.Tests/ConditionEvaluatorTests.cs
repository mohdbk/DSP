using Dsp.Platform.Domain.Conditions;
using Dsp.Workflow.Domain.Processes;

namespace Dsp.Workflow.Domain.Tests;

public class ConditionEvaluatorTests
{
    private static bool Eval(string? actual, ConditionOperator op, string? expected) => ConditionEvaluator.Evaluate(new ConditionValue(actual), op, expected);

    [Fact]
    public void Numbers_compare_numerically_not_as_text()
    {
        Assert.True(Eval("10", ConditionOperator.GreaterThan, "9"));   // as text "10" < "9"
        Assert.True(Eval("3", ConditionOperator.Equal, "3.0"));
        Assert.False(Eval("1", ConditionOperator.GreaterThan, "1"));
        Assert.True(Eval("1", ConditionOperator.GreaterThanOrEqual, "1"));
    }

    [Fact]
    public void Dates_booleans_and_text()
    {
        Assert.True(Eval("2026-12-04", ConditionOperator.GreaterThan, "2026-06-30"));
        Assert.True(Eval("true", ConditionOperator.Equal, "TRUE"));
        Assert.True(Eval("Approved", ConditionOperator.Equal, "approved"));
        Assert.True(Eval("Sharjah", ConditionOperator.NotEqual, "dubai"));
        Assert.True(Eval("Gulf Trading LLC", ConditionOperator.Contains, "trading"));
    }

    [Fact]
    public void Lists_and_missing_values()
    {
        var activities = new ConditionValue(null, ["4610", "4690"]);
        Assert.True(ConditionEvaluator.Evaluate(activities, ConditionOperator.Contains, "4690"));
        Assert.False(ConditionEvaluator.Evaluate(activities, ConditionOperator.Contains, "1234"));
        Assert.True(ConditionEvaluator.Evaluate(activities, ConditionOperator.IsSet, null));
        Assert.True(ConditionEvaluator.Evaluate(new ConditionValue(null, []), ConditionOperator.IsNotSet, null));

        Assert.True(ConditionEvaluator.Evaluate(ConditionValue.Missing, ConditionOperator.IsNotSet, null));
        Assert.False(ConditionEvaluator.Evaluate(ConditionValue.Missing, ConditionOperator.Equal, "x"));
        Assert.False(ConditionEvaluator.Evaluate(ConditionValue.Missing, ConditionOperator.GreaterThan, "0"));
        Assert.True(ConditionEvaluator.Evaluate(ConditionValue.Missing, ConditionOperator.NotEqual, "x"));
        Assert.False(Eval("  ", ConditionOperator.IsSet, null));
    }

    [Fact]
    public void All_and_any()
    {
        Assert.False(ConditionEvaluator.Combine([true, false], ConditionMatch.All));
        Assert.True(ConditionEvaluator.Combine([true, false], ConditionMatch.Any));
        Assert.True(ConditionEvaluator.Combine([], ConditionMatch.All));
    }

    [Fact]
    public void Conditions_without_a_value_survive_a_json_round_trip()
    {
        var json = System.Text.Json.JsonSerializer.Serialize(new[] { new ProcessCondition("field", ConditionOperator.IsSet) { Field = "renewal/reason" } }, ProcessJson.Options);
        var back = System.Text.Json.JsonSerializer.Deserialize<ProcessCondition[]>(json, ProcessJson.Options)!;
        Assert.Equal(("renewal/reason", ConditionOperator.IsSet, (string?)null), (back[0].Field, back[0].Operator, back[0].Value));
        Assert.Contains("\"isSet\"", json);
    }
}
