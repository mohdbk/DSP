using System.Security.Cryptography;

namespace Dsp.Platform.Domain;

/// <summary>
/// Codes printed on certificates and shown on records so anyone can check them on the public verify page. Random, so they
/// cannot be guessed or listed (unlike sequential numbers); 12 characters from an alphabet without look-alikes (0/O, 1/I).
/// </summary>
public static class VerificationCodes
{
    public const int Length = 12;

    private const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    public static string New() =>
        string.Create(Length, 0, (span, _) =>
        {
            for (var i = 0; i < span.Length; i++)
            {
                span[i] = Alphabet[RandomNumberGenerator.GetInt32(Alphabet.Length)];
            }
        });

    /// <summary>"xnla-uql8 d5bf" → "XNLAUQL8D5BF"; null when it cannot be a code.</summary>
    public static string? Normalize(string? value)
    {
        var code = new string([.. (value ?? string.Empty).Where(c => c is not ('-' or ' '))]).ToUpperInvariant();
        return code.Length == Length && code.All(Alphabet.Contains) ? code : null;
    }
}
