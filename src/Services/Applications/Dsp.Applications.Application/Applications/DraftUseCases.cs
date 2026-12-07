using Dsp.Applications.Application.Abstractions;
using Dsp.Applications.Domain.Applications;
using Dsp.Platform.Application.Abstractions;
using Dsp.Platform.Application.Lists;
using Dsp.Platform.Application.Messaging;
using Dsp.Platform.Domain;
using Dsp.Platform.Domain.Localization;

namespace Dsp.Applications.Application.Applications;

public sealed record DraftSummaryDto(Guid ServiceId, LocalizedText ServiceName, DateTimeOffset UpdatedAt);

public sealed record DraftDto(Guid ServiceId, LocalizedText ServiceName, System.Text.Json.JsonElement Data, Guid? OnBehalfOfEntityId, DateTimeOffset UpdatedAt);

internal static class DraftErrors
{
    public static Error NotFound => Error.NotFound("Drafts.NotFound", "There is no draft for this service.");
}

public sealed record ListMyDraftsQuery(ListRequest List) : IQuery<ListPage<DraftSummaryDto>>;

internal sealed class ListMyDraftsHandler(IApplicationDraftRepository drafts, ICurrentUser user, IListExecutor lists) : IQueryHandler<ListMyDraftsQuery, ListPage<DraftSummaryDto>>
{
    private static readonly ListSpec<ApplicationDraft> Spec = new ListSpec<ApplicationDraft>()
        .Sort("updatedAt", d => d.UpdatedAt)
        .DefaultSort("-updatedAt");

    public async Task<Result<ListPage<DraftSummaryDto>>> Handle(ListMyDraftsQuery query, CancellationToken cancellationToken) =>
        await lists.ExecuteAsync(drafts.QueryForUser(user.UserId), Spec, query.List, d => new DraftSummaryDto(d.ServiceId, d.ServiceName, d.UpdatedAt), cancellationToken);
}

public sealed record GetMyDraftQuery(Guid ServiceId) : IQuery<DraftDto>;

internal sealed class GetMyDraftHandler(IApplicationDraftRepository drafts, ICurrentUser user) : IQueryHandler<GetMyDraftQuery, DraftDto>
{
    public async Task<Result<DraftDto>> Handle(GetMyDraftQuery query, CancellationToken cancellationToken) =>
        await drafts.GetAsync(user.UserId, query.ServiceId, cancellationToken) is { } d
            ? new DraftDto(d.ServiceId, d.ServiceName, System.Text.Json.JsonDocument.Parse(d.Data).RootElement.Clone(), d.OnBehalfOfEntityId, d.UpdatedAt)
            : DraftErrors.NotFound;
}

public sealed record SaveMyDraftCommand(Guid ServiceId, System.Text.Json.JsonElement Data, Guid? OnBehalfOfEntityId) : ICommand<DraftDto>;

internal sealed class SaveMyDraftHandler(IApplicationDraftRepository drafts, ICatalogClient catalog, ICurrentUser user, IUnitOfWork uow, TimeProvider clock)
    : ICommandHandler<SaveMyDraftCommand, DraftDto>
{
    public async Task<Result<DraftDto>> Handle(SaveMyDraftCommand c, CancellationToken cancellationToken)
    {
        if (c.Data.ValueKind != System.Text.Json.JsonValueKind.Object)
        {
            return Error.Validation("Drafts.Invalid", "The draft must be the form data object.", new Dictionary<string, string[]> { ["data"] = ["Expected an object."] });
        }

        var now = clock.GetUtcNow();
        var json = c.Data.GetRawText();
        ApplicationDraft draft;
        if (await drafts.GetAsync(user.UserId, c.ServiceId, cancellationToken) is { } existing)
        {
            var updated = existing.Update(existing.ServiceName, json, c.OnBehalfOfEntityId, now);
            if (updated.IsFailure)
            {
                return updated.Error;
            }

            draft = existing;
        }
        else
        {
            if (await catalog.GetPublishedServiceAsync(c.ServiceId, cancellationToken) is not { } service)
            {
                return Error.NotFound("Drafts.ServiceNotFound", "The service is not available.");
            }

            var created = ApplicationDraft.Create(user.UserId, c.ServiceId, service.Name, json, c.OnBehalfOfEntityId, now);
            if (created.IsFailure)
            {
                return created.Error;
            }

            draft = created.Value;
            drafts.Add(draft);
        }

        await uow.SaveChangesAsync(cancellationToken);
        return new DraftDto(draft.ServiceId, draft.ServiceName, c.Data.Clone(), draft.OnBehalfOfEntityId, draft.UpdatedAt);
    }
}

public sealed record DeleteMyDraftCommand(Guid ServiceId) : ICommand<Unit>;

internal sealed class DeleteMyDraftHandler(IApplicationDraftRepository drafts, ICurrentUser user, IUnitOfWork uow) : ICommandHandler<DeleteMyDraftCommand, Unit>
{
    public async Task<Result<Unit>> Handle(DeleteMyDraftCommand c, CancellationToken cancellationToken)
    {
        if (await drafts.GetAsync(user.UserId, c.ServiceId, cancellationToken) is { } draft)
        {
            drafts.Remove(draft);
            await uow.SaveChangesAsync(cancellationToken);
        }

        return Unit.Value;
    }
}
