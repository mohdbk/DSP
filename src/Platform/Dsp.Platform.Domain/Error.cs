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

    /// <summary>The description as a translatable <see cref="Message"/> (written in the reader's language), if it has one.</summary>
    public Message? Text { get; init; }

    /// <summary>Translatable field messages (field → messages); <see cref="Details"/> holds the same in English.</summary>
    public IReadOnlyDictionary<string, Message[]>? FieldMessages { get; init; }

    /// <summary>A validation error with translatable messages: every field's problems at once (see <see cref="FieldErrors"/>).</summary>
    public static Error Invalid(string code, Message description, IReadOnlyDictionary<string, Message[]> fields) =>
        new(code, description.Format(), ErrorType.Validation)
        {
            Text = description,
            FieldMessages = fields,
            Details = fields.ToDictionary(f => f.Key, f => f.Value.Select(m => m.Format()).ToArray(), StringComparer.Ordinal),
        };

    /// <summary>A validation error about the request as a whole (no single field).</summary>
    public static Error Invalid(string code, Message description) =>
        Invalid(code, description, new Dictionary<string, Message[]>(StringComparer.Ordinal));

    /// <summary>A validation error about one field.</summary>
    public static Error Invalid(string code, string field, Message message) =>
        Invalid(code, message, new Dictionary<string, Message[]>(StringComparer.Ordinal) { [field] = [message] });

    /// <summary>This error with a translatable description (any error type).</summary>
    public Error Localized(Message text) => this with { Description = text.Format(), Text = text };
}
