using Dsp.Content.Application.Abstractions;
using Dsp.Content.Domain.Media;
using Dsp.Content.Domain.Slides;
using Dsp.Contracts.Content;
using Dsp.Platform.Application.Abstractions;
using Dsp.Platform.Application.Messaging;
using Dsp.Platform.Domain;
using Dsp.Platform.Domain.Localization;

namespace Dsp.Content.Application.Slides;

internal static class SlideErrors
{
    public static Error NotFound(Guid id) => Error.NotFound("Content.SlideNotFound", $"Slide '{id}' was not found.");
}

// ---------- Queries ----------

public sealed record GetPublicHeroSlidesQuery : IQuery<IReadOnlyList<HeroSlideDto>>;

internal sealed class GetPublicHeroSlidesHandler(IHeroSlideRepository slides, IMediaRepository media, TimeProvider clock)
    : IQueryHandler<GetPublicHeroSlidesQuery, IReadOnlyList<HeroSlideDto>>
{
    public async Task<Result<IReadOnlyList<HeroSlideDto>>> Handle(GetPublicHeroSlidesQuery query, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var visible = (await slides.ListAsync(cancellationToken)).Where(s => s.IsVisibleAt(now)).OrderBy(s => s.SortOrder).ToList();
        var assets = await media.GetManyAsync(visible.SelectMany(s => s.ReferencedMediaIds), cancellationToken);
        return visible.Select(s => s.ToPublic(assets)).ToList();
    }
}

public sealed record GetAdminHeroSlidesQuery : IQuery<IReadOnlyList<AdminHeroSlideDto>>;

internal sealed class GetAdminHeroSlidesHandler(IHeroSlideRepository slides, IMediaRepository media, TimeProvider clock)
    : IQueryHandler<GetAdminHeroSlidesQuery, IReadOnlyList<AdminHeroSlideDto>>
{
    public async Task<Result<IReadOnlyList<AdminHeroSlideDto>>> Handle(GetAdminHeroSlidesQuery query, CancellationToken cancellationToken)
    {
        var all = (await slides.ListAsync(cancellationToken)).OrderBy(s => s.SortOrder).ToList();
        var assets = await media.GetManyAsync(all.SelectMany(s => s.ReferencedMediaIds), cancellationToken);
        var now = clock.GetUtcNow();
        return all.Select(s => s.ToAdmin(assets, now)).ToList();
    }
}

// ---------- Commands ----------

/// <summary>Turns API input into domain data and checks that referenced media exist and have the right kind.</summary>
internal sealed class SlideInputMapper(IMediaRepository media)
{
    public async Task<Result<HeroSlideData>> MapAsync(HeroSlideInput input, CancellationToken cancellationToken)
    {
        if (!Enum.TryParse<MediaKind>(input.Kind, ignoreCase: true, out var kind))
        {
            return Error.Validation("Content.InvalidSlide", "Kind must be 'video' or 'image'.",
                new Dictionary<string, string[]> { ["kind"] = ["Kind must be 'video' or 'image'."] });
        }

        var videoIds = input.VideoMediaIds ?? [];
        var all = videoIds.Concat(new[] { input.PosterMediaId, input.ImageMediaId }.OfType<Guid>()).ToList();
        var assets = await media.GetManyAsync(all, cancellationToken);
        var errors = new Dictionary<string, string[]>();

        if (kind == MediaKind.Video)
        {
            if (videoIds.Any(id => !assets.TryGetValue(id, out var a) || a.Kind != MediaKind.Video))
                errors["videoMediaIds"] = ["Every video source must be an uploaded video."];
            if (input.PosterMediaId is { } poster && (!assets.TryGetValue(poster, out var p) || p.Kind != MediaKind.Image))
                errors["posterMediaId"] = ["The poster must be an uploaded image."];
        }
        else if (input.ImageMediaId is { } image && (!assets.TryGetValue(image, out var i) || i.Kind != MediaKind.Image))
        {
            errors["imageMediaId"] = ["The image must be an uploaded image."];
        }

        if (errors.Count > 0)
        {
            return Error.Validation("Content.InvalidSlide", "The slide references missing or wrong media.", errors);
        }

        return new HeroSlideData(
            kind, videoIds, input.PosterMediaId, input.ImageMediaId,
            input.Title ?? LocalizedText.Empty, input.Subtitle ?? LocalizedText.Empty, input.Alt ?? LocalizedText.Empty,
            input.Cta is { } cta ? new CallToAction(cta.Label, cta.Href.Trim()) : null,
            input.DurationSeconds, input.StartsAt, input.EndsAt, input.IsActive);
    }
}

public sealed record CreateHeroSlideCommand(HeroSlideInput Input) : ICommand<AdminHeroSlideDto>;

internal sealed class CreateHeroSlideHandler(
    IHeroSlideRepository slides, IMediaRepository media, SlideInputMapper mapper, LanguageSettings languages,
    ICurrentUser user, IUnitOfWork uow, IEventBus bus, TimeProvider clock) : ICommandHandler<CreateHeroSlideCommand, AdminHeroSlideDto>
{
    public async Task<Result<AdminHeroSlideDto>> Handle(CreateHeroSlideCommand command, CancellationToken cancellationToken)
    {
        var data = await mapper.MapAsync(command.Input, cancellationToken);
        if (data.IsFailure)
        {
            return data.Error;
        }

        var existing = await slides.ListAsync(cancellationToken);
        var now = clock.GetUtcNow();
        var slide = HeroSlide.Create(data.Value, existing.Count == 0 ? 0 : existing.Max(s => s.SortOrder) + 1, languages.RequiredCodes, user.UserId, now);
        if (slide.IsFailure)
        {
            return slide.Error;
        }

        slides.Add(slide.Value);
        await bus.PublishAsync(new HeroSlidesChanged(now), cancellationToken);
        await uow.SaveChangesAsync(cancellationToken);
        return slide.Value.ToAdmin(await media.GetManyAsync(slide.Value.ReferencedMediaIds, cancellationToken), now);
    }
}

public sealed record UpdateHeroSlideCommand(Guid Id, HeroSlideInput Input) : ICommand<AdminHeroSlideDto>;

internal sealed class UpdateHeroSlideHandler(
    IHeroSlideRepository slides, IMediaRepository media, SlideInputMapper mapper, LanguageSettings languages,
    ICurrentUser user, IUnitOfWork uow, IEventBus bus, TimeProvider clock) : ICommandHandler<UpdateHeroSlideCommand, AdminHeroSlideDto>
{
    public async Task<Result<AdminHeroSlideDto>> Handle(UpdateHeroSlideCommand command, CancellationToken cancellationToken)
    {
        var slide = await slides.GetAsync(command.Id, cancellationToken);
        if (slide is null)
        {
            return SlideErrors.NotFound(command.Id);
        }

        var data = await mapper.MapAsync(command.Input, cancellationToken);
        if (data.IsFailure)
        {
            return data.Error;
        }

        var now = clock.GetUtcNow();
        var updated = slide.Update(data.Value, languages.RequiredCodes, user.UserId, now);
        if (updated.IsFailure)
        {
            return updated.Error;
        }

        await bus.PublishAsync(new HeroSlidesChanged(now), cancellationToken);
        await uow.SaveChangesAsync(cancellationToken);
        return slide.ToAdmin(await media.GetManyAsync(slide.ReferencedMediaIds, cancellationToken), now);
    }
}

public enum SlideAction
{
    Delete,
    Activate,
    Deactivate,
}

public sealed record HeroSlideActionCommand(Guid Id, SlideAction Action) : ICommand<Unit>;

internal sealed class HeroSlideActionHandler(IHeroSlideRepository slides, ICurrentUser user, IUnitOfWork uow, IEventBus bus, TimeProvider clock)
    : ICommandHandler<HeroSlideActionCommand, Unit>
{
    public async Task<Result<Unit>> Handle(HeroSlideActionCommand command, CancellationToken cancellationToken)
    {
        var slide = await slides.GetAsync(command.Id, cancellationToken);
        if (slide is null)
        {
            return SlideErrors.NotFound(command.Id);
        }

        var now = clock.GetUtcNow();
        switch (command.Action)
        {
            case SlideAction.Delete:
                slides.Remove(slide);
                break;
            case SlideAction.Activate:
                slide.SetActive(true, user.UserId, now);
                break;
            case SlideAction.Deactivate:
                slide.SetActive(false, user.UserId, now);
                break;
        }

        await bus.PublishAsync(new HeroSlidesChanged(now), cancellationToken);
        await uow.SaveChangesAsync(cancellationToken);
        return Unit.Value;
    }
}

public sealed record ReorderHeroSlidesCommand(IReadOnlyList<Guid> Ids) : ICommand<Unit>;

internal sealed class ReorderHeroSlidesHandler(IHeroSlideRepository slides, ICurrentUser user, IUnitOfWork uow, IEventBus bus, TimeProvider clock)
    : ICommandHandler<ReorderHeroSlidesCommand, Unit>
{
    public async Task<Result<Unit>> Handle(ReorderHeroSlidesCommand command, CancellationToken cancellationToken)
    {
        var all = await slides.ListAsync(cancellationToken);
        if (command.Ids.Count != all.Count || command.Ids.Distinct().Count() != all.Count || command.Ids.Any(id => all.All(s => s.Id != id)))
        {
            return Error.Validation("Content.InvalidOrder", "Send every slide id exactly once.",
                new Dictionary<string, string[]> { ["ids"] = ["Send every slide id exactly once."] });
        }

        var now = clock.GetUtcNow();
        for (var i = 0; i < command.Ids.Count; i++)
        {
            all.Single(s => s.Id == command.Ids[i]).MoveTo(i, user.UserId, now);
        }

        await bus.PublishAsync(new HeroSlidesChanged(now), cancellationToken);
        await uow.SaveChangesAsync(cancellationToken);
        return Unit.Value;
    }
}
