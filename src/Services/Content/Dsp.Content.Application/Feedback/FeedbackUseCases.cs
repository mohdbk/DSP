using Dsp.Content.Domain.Feedback;
using Dsp.Platform.Application.Abstractions;
using Dsp.Platform.Application.Lists;
using Dsp.Platform.Application.Messaging;
using Dsp.Platform.Domain;

namespace Dsp.Content.Application.Feedback;

public interface IFeedbackRepository
{
    IQueryable<PageFeedback> Query();
    void Add(PageFeedback feedback);
}

public sealed record SubmitFeedbackCommand(string PagePath, bool Helpful, FeedbackReason? Reason, string? Comment, string? Language) : ICommand<Unit>;

internal sealed class SubmitFeedbackHandler(IFeedbackRepository feedback, ICurrentUser user, IUnitOfWork uow, TimeProvider clock) : ICommandHandler<SubmitFeedbackCommand, Unit>
{
    public async Task<Result<Unit>> Handle(SubmitFeedbackCommand c, CancellationToken cancellationToken)
    {
        var created = PageFeedback.Create(c.PagePath, c.Helpful, c.Reason, c.Comment, c.Language, user.IsAuthenticated ? user.UserId : null, clock.GetUtcNow());
        if (created.IsFailure)
        {
            return created.Error;
        }

        feedback.Add(created.Value);
        await uow.SaveChangesAsync(cancellationToken);
        return Unit.Value;
    }
}

public sealed record FeedbackDto(Guid Id, string PagePath, bool Helpful, FeedbackReason? Reason, string? Comment, string Language, DateTimeOffset CreatedAt);

public sealed record ListFeedbackQuery(ListRequest List) : IQuery<ListPage<FeedbackDto>>;

internal sealed class ListFeedbackHandler(IFeedbackRepository feedback, IListExecutor lists) : IQueryHandler<ListFeedbackQuery, ListPage<FeedbackDto>>
{
    private static readonly ListSpec<PageFeedback> Spec = new ListSpec<PageFeedback>()
        .Search((q, text) => q.Where(f => f.PagePath.Contains(text) || (f.Comment != null && f.Comment.Contains(text))))
        .Sort("createdAt", f => f.CreatedAt)
        .Sort("pagePath", f => f.PagePath)
        .DefaultSort("-createdAt")
        .FilterBool("helpful", f => f.Helpful)
        .FilterEnum("reason", (PageFeedback f) => f.Reason ?? FeedbackReason.Other)
        .FilterIn("pagePath", f => f.PagePath)
        .FilterIn("language", f => f.Language)
        .FilterBool("hasComment", f => f.Comment != null)
        .RangeDate("createdAt", f => f.CreatedAt)
        .Facet("helpful", f => f.Helpful)
        .Facet("reason", f => f.Reason)
        .Facet("pagePath", f => f.PagePath)
        .Facet("language", f => f.Language);

    public async Task<Result<ListPage<FeedbackDto>>> Handle(ListFeedbackQuery query, CancellationToken cancellationToken) =>
        await lists.ExecuteAsync(feedback.Query(), Spec, query.List, f => new FeedbackDto(f.Id, f.PagePath, f.Helpful, f.Reason, f.Comment, f.Language, f.CreatedAt), cancellationToken);
}
