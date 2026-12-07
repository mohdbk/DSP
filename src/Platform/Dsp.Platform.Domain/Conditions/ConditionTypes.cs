using System.Text.Json;
using System.Text.Json.Serialization;

namespace Dsp.Platform.Domain.Conditions;

[JsonConverter(typeof(CamelCaseEnumConverter<ConditionMatch>))]
public enum ConditionMatch
{
    /// <summary>Every condition must hold (AND).</summary>
    All,

    /// <summary>At least one condition must hold (OR).</summary>
    Any,
}

[JsonConverter(typeof(CamelCaseEnumConverter<ConditionOperator>))]
public enum ConditionOperator
{
    Equal,
    NotEqual,
    GreaterThan,
    GreaterThanOrEqual,
    LessThan,
    LessThanOrEqual,

    /// <summary>A list contains the value, or a text contains it (case-insensitive).</summary>
    Contains,

    /// <summary>Has a value (not missing, not empty).</summary>
    IsSet,

    /// <summary>Missing or empty.</summary>
    IsNotSet,
}

/// <summary>Enums in definition JSON (processes, service rules) are camelCase like every other name in those formats.</summary>
public sealed class CamelCaseEnumConverter<TEnum>() : JsonStringEnumConverter<TEnum>(JsonNamingPolicy.CamelCase, allowIntegerValues: false)
    where TEnum : struct, Enum;
