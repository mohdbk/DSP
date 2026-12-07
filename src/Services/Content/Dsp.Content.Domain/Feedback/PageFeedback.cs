using Dsp.Platform.Domain;

namespace Dsp.Content.Domain.Feedback;

public enum FeedbackReason
{
    NotFound,
    HardToUnderstand,
    TechnicalProblem,
    Other,
}

/// <summary>A "Was this page helpful?" answer (Customer Pulse): anonymous, with an optional reason and comment.</summary>
public sealed class PageFeedback : AggregateRoot<Guid>
{
    public const int MaxCommentLength = 1000;

    private PageFeedback() { } // EF Core

    public string PagePath { get; private set; } = null!;
    public bool Helpful { get; private set; }
    public FeedbackReason? Reason { get; private set; }
    public string? Comment { get; private set; }
    public string Language { get; private set; } = "en";
    public string? UserId { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    public static Result<PageFeedback> Create(string pagePath, bool helpful, FeedbackReason? reason, string? comment, string? language, string? userId, DateTimeOffset now)
    {
        var path = (pagePath ?? string.Empty).Trim();
        if (path.Length is 0 or > 300 || !path.StartsWith('/'))
        {
            return Error.Validation("Feedback.Invalid", "The page is required.", new Dictionary<string, string[]> { ["pagePath"] = ["A site path such as /services."] });
        }

        if ((comment?.Length ?? 0) > MaxCommentLength)
        {
            return Error.Validation("Feedback.Invalid", "The comment is too long.", new Dictionary<string, string[]> { ["comment"] = [$"At most {MaxCommentLength} characters."] });
        }

        var query = path.IndexOf('?');
        return new PageFeedback
        {
            Id = Guid.CreateVersion7(),
            PagePath = query >= 0 ? path[..query] : path, // never keep query strings (they may carry personal data)
            Helpful = helpful,
            Reason = helpful ? null : reason,
            Comment = string.IsNullOrWhiteSpace(comment) ? null : comment.Trim(),
            Language = language is { Length: >= 2 and <= 10 } ? language : "en",
            UserId = userId,
            CreatedAt = now,
        };
    }
}
