namespace Dsp.Registry.Domain.Entities;

/// <summary>
/// A person as the registry knows them: their UAE PASS account and/or their Emirates ID. Representatives can be added by
/// Emirates ID (what people know of each other) and are recognised when they sign in, from the ID in their UAE PASS token.
/// </summary>
public sealed record Person
{
    private Person(string? userId, string? emiratesId) => (UserId, EmiratesId) = (userId, emiratesId);

    public string? UserId { get; }

    /// <summary>15 digits, no dashes.</summary>
    public string? EmiratesId { get; }

    public bool IsKnown => UserId is not null || EmiratesId is not null;

    public static Person Of(string? userId, string? emiratesId) =>
        new(string.IsNullOrWhiteSpace(userId) ? null : userId.Trim(), NormalizeEmiratesId(emiratesId));

    public static Person ByEmiratesId(string? emiratesId) => Of(null, emiratesId);

    /// <summary>"784-1990-1234567-1" or "784199012345671" → "784199012345671"; null when it is not an Emirates ID.</summary>
    public static string? NormalizeEmiratesId(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var digits = new string([.. value.Where(c => c is not ('-' or ' '))]);
        return digits.Length == 15 && digits.StartsWith("784", StringComparison.Ordinal) && digits.All(char.IsAsciiDigit) ? digits : null;
    }

    /// <summary>784-YYYY-NNNNNNN-C, for display.</summary>
    public static string? FormatEmiratesId(string? digits) =>
        digits is { Length: 15 } ? $"{digits[..3]}-{digits[3..7]}-{digits[7..14]}-{digits[14]}" : digits;
}
