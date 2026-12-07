namespace Dsp.Platform.Domain;

public enum ErrorType
{
    Failure,
    Validation,
    NotFound,
    Conflict,
    Forbidden,

    /// <summary>A service the request depends on is down; the same request may succeed later (HTTP 503).</summary>
    Unavailable,
}

public sealed record Error(string Code, string Description, ErrorType Type = ErrorType.Failure)
{
    public static readonly Error None = new(string.Empty, string.Empty);

    /// <summary>Field-level validation messages (field → messages) for <see cref="ErrorType.Validation"/>.</summary>
    public IReadOnlyDictionary<string, string[]>? Details { get; init; }

    /// <summary>Extra machine-readable facts for the client (added to the problem response next to "code").</summary>
    public IReadOnlyDictionary<string, object?>? Extensions { get; init; }

    public static Error NotFound(string code, string description) => new(code, description, ErrorType.NotFound);
    public static Error Conflict(string code, string description) => new(code, description, ErrorType.Conflict);
    public static Error Forbidden(string code, string description) => new(code, description, ErrorType.Forbidden);
    public static Error Unavailable(string code, string description) => new(code, description, ErrorType.Unavailable);

    public static Error Validation(string code, string description, IReadOnlyDictionary<string, string[]>? details = null) =>
        new(code, description, ErrorType.Validation) { Details = details };
}
