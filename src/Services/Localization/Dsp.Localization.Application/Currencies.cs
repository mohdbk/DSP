using Dsp.Localization.Domain.Currencies;
using Dsp.Platform.Application.Abstractions;
using Dsp.Platform.Application.Lists;
using Dsp.Platform.Application.Messaging;
using Dsp.Platform.Domain;
using Dsp.Platform.Domain.Localization;

namespace Dsp.Localization.Application;

public interface ICurrencyRepository
{
    Task<IReadOnlyList<Currency>> ListAsync(CancellationToken cancellationToken);
    void Add(Currency currency);
    void Remove(Currency currency);
}

/// <summary>GET /api/localization/currencies: enabled currencies (by order) and the default, for formatting amounts.</summary>
public sealed record CurrenciesDto(string Default, IReadOnlyList<PublicCurrencyDto> Currencies);

public sealed record PublicCurrencyDto(string Code, LocalizedText Names, LocalizedText Units, string? Symbol, int Decimals);

public sealed record AdminCurrencyDto(string Code, LocalizedText Names, LocalizedText Units, string? Symbol, int Decimals, bool IsEnabled, bool IsDefault, int SortOrder);

public sealed record CurrencyInput(string? Code, LocalizedText? Names, LocalizedText? Units, string? Symbol, int Decimals, bool IsEnabled, bool IsDefault, int SortOrder)
{
    public CurrencyDetails ToDetails() => new(Names ?? LocalizedText.Empty, Units ?? LocalizedText.Empty, Decimals, IsEnabled, SortOrder, Symbol);
}

public static class CurrencyMapping
{
    public static AdminCurrencyDto ToAdmin(this Currency c) => new(c.Code, c.Names, c.Units, c.Symbol, c.Decimals, c.IsEnabled, c.IsDefault, c.SortOrder);

    public static CurrenciesDto ToPublic(IEnumerable<Currency> all)
    {
        var enabled = all.Where(c => c.IsEnabled).OrderBy(c => c.SortOrder).ThenBy(c => c.Code, StringComparer.Ordinal).ToList();
        return new CurrenciesDto(
            enabled.FirstOrDefault(c => c.IsDefault)?.Code ?? enabled.FirstOrDefault()?.Code ?? string.Empty,
            [.. enabled.Select(c => new PublicCurrencyDto(c.Code, c.Names, c.Units, c.Symbol, c.Decimals))]);
    }

    public static readonly ListSpec<AdminCurrencyDto> List = new ListSpec<AdminCurrencyDto>()
        .Search((q, text) => q.Where(c => c.Code.Contains(text, StringComparison.OrdinalIgnoreCase)
            || c.Names.Values.Values.Any(v => v.Contains(text, StringComparison.OrdinalIgnoreCase))))
        .Sort("sortOrder", c => c.SortOrder)
        .Sort("code", c => c.Code)
        .DefaultSort("sortOrder", "code")
        .FilterBool("isEnabled", c => c.IsEnabled);
}

public sealed record GetPublicCurrenciesQuery : IQuery<CurrenciesDto>;

internal sealed class GetPublicCurrenciesHandler(ICurrencyRepository currencies) : IQueryHandler<GetPublicCurrenciesQuery, CurrenciesDto>
{
    public async Task<Result<CurrenciesDto>> Handle(GetPublicCurrenciesQuery query, CancellationToken cancellationToken) =>
        CurrencyMapping.ToPublic(await currencies.ListAsync(cancellationToken));
}

public sealed record ListAdminCurrenciesQuery : IQuery<IReadOnlyList<AdminCurrencyDto>>;

internal sealed class ListAdminCurrenciesHandler(ICurrencyRepository currencies) : IQueryHandler<ListAdminCurrenciesQuery, IReadOnlyList<AdminCurrencyDto>>
{
    public async Task<Result<IReadOnlyList<AdminCurrencyDto>>> Handle(ListAdminCurrenciesQuery query, CancellationToken cancellationToken) =>
        (await currencies.ListAsync(cancellationToken)).Select(c => c.ToAdmin()).ToList();
}

/// <summary>Add (IsNew) or edit (Code = route) a currency.</summary>
public sealed record SaveCurrencyCommand(string Code, CurrencyInput Input, bool IsNew) : ICommand<AdminCurrencyDto>;

internal sealed class SaveCurrencyHandler(ICurrencyRepository currencies, ILanguageRepository languages, IUnitOfWork uow) : ICommandHandler<SaveCurrencyCommand, AdminCurrencyDto>
{
    public async Task<Result<AdminCurrencyDto>> Handle(SaveCurrencyCommand command, CancellationToken cancellationToken)
    {
        var code = (command.Code ?? string.Empty).Trim().ToUpperInvariant();
        var all = (await currencies.ListAsync(cancellationToken)).ToList();
        var currency = all.FirstOrDefault(c => c.Code == code);
        var details = command.Input.ToDetails();

        // The same rule as the form: the name in every required language (Localization → Languages).
        var required = (await languages.ListAsync(cancellationToken)).Where(l => l.IsEnabled && l.IsRequired).Select(l => l.Code).ToList();

        if (command.IsNew)
        {
            if (currency is not null)
            {
                return CurrencyErrors.Duplicate(code);
            }

            var created = Currency.Create(code, details, required);
            if (created.IsFailure)
            {
                return created.Error;
            }

            currency = created.Value;
            currencies.Add(currency);
            all.Add(currency);
        }
        else
        {
            if (currency is null)
            {
                return CurrencyErrors.NotFound(code);
            }

            if (currency.IsDefault && !command.Input.IsDefault)
            {
                return CurrencyErrors.Invalid("isDefault", CurrencyMessages.KeepDefault);
            }

            if (currency.Update(details, required) is { IsFailure: true } failed)
            {
                return failed.Error;
            }
        }

        if (command.Input.IsDefault || all.Count(c => c.IsDefault) == 0)
        {
            if (CurrencySet.MakeDefault(all, currency) is { IsFailure: true } notDefault)
            {
                return notDefault.Error;
            }
        }

        if (CurrencySet.Validate(all) is { IsFailure: true } invalid)
        {
            return invalid.Error;
        }

        await uow.SaveChangesAsync(cancellationToken);
        return currency.ToAdmin();
    }
}

public sealed record DeleteCurrencyCommand(string Code) : ICommand<Unit>;

/// <summary>
/// Deletes a currency that is not the default. Amounts already stored keep their code and are still shown (with the code
/// as the unit); disable a currency instead to keep its labels.
/// </summary>
internal sealed class DeleteCurrencyHandler(ICurrencyRepository currencies, IUnitOfWork uow) : ICommandHandler<DeleteCurrencyCommand, Unit>
{
    public async Task<Result<Unit>> Handle(DeleteCurrencyCommand command, CancellationToken cancellationToken)
    {
        var currency = (await currencies.ListAsync(cancellationToken)).FirstOrDefault(c => c.Code == command.Code.ToUpperInvariant());
        if (currency is null)
        {
            return CurrencyErrors.NotFound(command.Code);
        }

        if (CurrencySet.CanDelete(currency) is { IsFailure: true } blocked)
        {
            return blocked.Error;
        }

        currencies.Remove(currency);
        await uow.SaveChangesAsync(cancellationToken);
        return Unit.Value;
    }
}
