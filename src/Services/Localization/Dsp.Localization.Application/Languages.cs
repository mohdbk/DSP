using Dsp.Contracts.Localization;
using Dsp.Localization.Domain.Languages;
using Dsp.Platform.Application.Abstractions;
using Dsp.Platform.Application.Messaging;
using Dsp.Platform.Domain;

namespace Dsp.Localization.Application;

public sealed record GetPublicLanguagesQuery : IQuery<LanguagesDto>;

internal sealed class GetPublicLanguagesHandler(ILanguageRepository languages) : IQueryHandler<GetPublicLanguagesQuery, LanguagesDto>
{
    public async Task<Result<LanguagesDto>> Handle(GetPublicLanguagesQuery query, CancellationToken cancellationToken)
    {
        var all = await languages.ListAsync(cancellationToken);
        var settings = LanguageSet.ToSettings(all);
        var byCode = all.ToDictionary(l => l.Code);
        return new LanguagesDto(
            settings.Default,
            [.. settings.Supported.Select(l => new PublicLanguageDto(l.Code, l.NativeName, l.EnglishName, l.Direction.Dir(), byCode[l.Code].IsRequired))],
            settings.RequiredCodes);
    }
}

public sealed record ListAdminLanguagesQuery : IQuery<IReadOnlyList<AdminLanguageDto>>;

internal sealed class ListAdminLanguagesHandler(ILanguageRepository languages) : IQueryHandler<ListAdminLanguagesQuery, IReadOnlyList<AdminLanguageDto>>
{
    public async Task<Result<IReadOnlyList<AdminLanguageDto>>> Handle(ListAdminLanguagesQuery query, CancellationToken cancellationToken) =>
        (await languages.ListAsync(cancellationToken)).OrderBy(l => l.SortOrder).ThenBy(l => l.Code, StringComparer.Ordinal).Select(l => l.ToAdmin()).ToList();
}

/// <summary>Add (Code set, no existing) or edit (Code = route) a language.</summary>
public sealed record SaveLanguageCommand(string Code, LanguageInput Input, bool IsNew) : ICommand<AdminLanguageDto>;

internal sealed class SaveLanguageHandler(ILanguageRepository languages, ILanguageCatalog catalog, IEventBus bus, IUnitOfWork uow, TimeProvider clock)
    : ICommandHandler<SaveLanguageCommand, AdminLanguageDto>
{
    public async Task<Result<AdminLanguageDto>> Handle(SaveLanguageCommand command, CancellationToken cancellationToken)
    {
        var code = command.Code.Trim().ToLowerInvariant();
        var all = (await languages.ListAsync(cancellationToken)).ToList();
        var language = all.FirstOrDefault(l => l.Code == code);
        var details = command.Input.ToDetails();

        if (command.IsNew)
        {
            if (language is not null)
            {
                return LanguageErrors.Duplicate(code);
            }

            var created = Language.Create(code, details);
            if (created.IsFailure)
            {
                return created.Error;
            }

            language = created.Value;
            languages.Add(language);
            all.Add(language);
        }
        else
        {
            if (language is null)
            {
                return LanguageErrors.NotFound(code);
            }

            if (language.IsDefault && !command.Input.IsDefault)
            {
                return Error.Validation("Localization.DefaultLanguage", "Choose another language as the default instead of unsetting it.",
                    new Dictionary<string, string[]> { ["isDefault"] = ["Make another language the default first."] });
            }

            var updated = language.Update(details);
            if (updated.IsFailure)
            {
                return updated.Error;
            }
        }

        if (command.Input.IsDefault || all.Count(l => l.IsDefault) == 0)
        {
            var made = LanguageSet.MakeDefault(all, language);
            if (made.IsFailure)
            {
                return made.Error;
            }
        }

        if (LanguageSet.Validate(all) is { IsFailure: true } invalid)
        {
            return invalid.Error;
        }

        await bus.PublishAsync(new LanguagesChanged(clock.GetUtcNow()), cancellationToken);
        await uow.SaveChangesAsync(cancellationToken);
        catalog.Update(LanguageSet.ToSettings(all));
        return language.ToAdmin();
    }
}

public sealed record DeleteLanguageCommand(string Code) : ICommand<Unit>;

internal sealed class DeleteLanguageHandler(ILanguageRepository languages, ILanguageCatalog catalog, IEventBus bus, IUnitOfWork uow, TimeProvider clock)
    : ICommandHandler<DeleteLanguageCommand, Unit>
{
    public async Task<Result<Unit>> Handle(DeleteLanguageCommand command, CancellationToken cancellationToken)
    {
        var all = (await languages.ListAsync(cancellationToken)).ToList();
        var language = all.FirstOrDefault(l => l.Code == command.Code.ToLowerInvariant());
        if (language is null)
        {
            return LanguageErrors.NotFound(command.Code);
        }

        if (LanguageSet.CanDelete(language) is { IsFailure: true } blocked)
        {
            return blocked.Error;
        }

        languages.Remove(language);
        all.Remove(language);
        await bus.PublishAsync(new LanguagesChanged(clock.GetUtcNow()), cancellationToken);
        await uow.SaveChangesAsync(cancellationToken);
        catalog.Update(LanguageSet.ToSettings(all));
        return Unit.Value;
    }
}
