using Dsp.Platform.Application.Lists;
using Dsp.Platform.Web.Lists;
using System.Text;
using Dsp.Contracts.Access;
using Dsp.Localization.Application;
using Dsp.Localization.Domain.Translations;
using Dsp.Platform.Application.Messaging;
using Dsp.Platform.Domain.Localization;
using Dsp.Platform.Web.Auth;
using Dsp.Platform.Web.Endpoints;

namespace Dsp.Localization.Api.Endpoints;

internal sealed class AdminLocalizationEndpoints : IEndpointModule
{
    public sealed record TranslationRequest(LocalizedText Values);

    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/localization/admin").WithTags("Localization administration");

        // ---- Languages ----
        group.MapGet("/languages", (ListQuery list, IListExecutor lists, IQueryHandler<ListAdminLanguagesQuery, IReadOnlyList<AdminLanguageDto>> h, CancellationToken ct) =>
                h.Handle(new ListAdminLanguagesQuery(), ct).ToListHttpAsync(LocalizationLists.Languages, list, lists, ct))
            .RequirePermission(Permissions.Localization.View);

        group.MapPost("/languages", async (LanguageInput input, ICommandHandler<SaveLanguageCommand, AdminLanguageDto> h, CancellationToken ct) =>
                (await h.Handle(new SaveLanguageCommand(input.Code ?? string.Empty, input, IsNew: true), ct))
                    .ToHttp(l => TypedResults.Created($"/api/localization/admin/languages/{l.Code}", l)))
            .RequirePermission(Permissions.Localization.Edit);

        group.MapPut("/languages/{code}", async (string code, LanguageInput input, ICommandHandler<SaveLanguageCommand, AdminLanguageDto> h, CancellationToken ct) =>
                (await h.Handle(new SaveLanguageCommand(code, input, IsNew: false), ct)).ToHttp())
            .RequirePermission(Permissions.Localization.Edit);

        group.MapDelete("/languages/{code}", async (string code, ICommandHandler<DeleteLanguageCommand, Unit> h, CancellationToken ct) =>
                (await h.Handle(new DeleteLanguageCommand(code), ct)).ToHttp(_ => TypedResults.NoContent()))
            .RequirePermission(Permissions.Localization.Edit);

        // ---- Currencies ----
        group.MapGet("/currencies", (ListQuery list, IListExecutor lists, IQueryHandler<ListAdminCurrenciesQuery, IReadOnlyList<AdminCurrencyDto>> h, CancellationToken ct) =>
                h.Handle(new ListAdminCurrenciesQuery(), ct).ToListHttpAsync(CurrencyMapping.List, list, lists, ct))
            .RequirePermission(Permissions.Localization.View);

        group.MapPost("/currencies", async (CurrencyInput input, ICommandHandler<SaveCurrencyCommand, AdminCurrencyDto> h, CancellationToken ct) =>
                (await h.Handle(new SaveCurrencyCommand(input.Code ?? string.Empty, input, IsNew: true), ct))
                    .ToHttp(c => TypedResults.Created($"/api/localization/admin/currencies/{c.Code}", c)))
            .RequirePermission(Permissions.Localization.Edit);

        group.MapPut("/currencies/{code}", async (string code, CurrencyInput input, ICommandHandler<SaveCurrencyCommand, AdminCurrencyDto> h, CancellationToken ct) =>
                (await h.Handle(new SaveCurrencyCommand(code, input, IsNew: false), ct)).ToHttp())
            .RequirePermission(Permissions.Localization.Edit);

        group.MapDelete("/currencies/{code}", async (string code, ICommandHandler<DeleteCurrencyCommand, Unit> h, CancellationToken ct) =>
                (await h.Handle(new DeleteCurrencyCommand(code), ct)).ToHttp(_ => TypedResults.NoContent()))
            .RequirePermission(Permissions.Localization.Edit);

        // ---- Translations ----
        group.MapGet("/translations", async (ListQuery list, IQueryHandler<SearchTranslationsQuery, ListPage<TranslationDto>> h, CancellationToken ct) =>
                (await h.Handle(new SearchTranslationsQuery(list.Request), ct)).ToHttp())
            .RequirePermission(Permissions.Localization.View);

        group.MapPut("/translations/{ns}/{key}", async (string ns, string key, TranslationRequest request,
                ICommandHandler<SaveTranslationCommand, TranslationDto> h, CancellationToken ct) =>
                (await h.Handle(new SaveTranslationCommand(ns.ToLowerInvariant(), key, request.Values ?? LocalizedText.Empty), ct)).ToHttp())
            .RequirePermission(Permissions.Localization.Edit);

        group.MapDelete("/translations/{ns}/{key}", async (string ns, string key, ICommandHandler<DeleteTranslationCommand, Unit> h, CancellationToken ct) =>
                (await h.Handle(new DeleteTranslationCommand(ns.ToLowerInvariant(), key), ct)).ToHttp(_ => TypedResults.NoContent()))
            .RequirePermission(Permissions.Localization.Edit);

        group.MapGet("/translations/export/{ns}/{lang}", async (string ns, string lang, IQueryHandler<GetResourceQuery, ResourceDto> h, CancellationToken ct) =>
                (await h.Handle(new GetResourceQuery(ns, lang), ct)).ToHttp(r => TypedResults.Ok(r.Values)))
            .RequirePermission(Permissions.Localization.Edit);

        // Body: flat { "key": "text" } or nested i18next JSON (flattened to dot keys).
        group.MapPost("/translations/import/{ns}/{lang}", async (string ns, string lang, HttpRequest request,
                ICommandHandler<ImportTranslationsCommand, ImportResult> h, CancellationToken ct) =>
            {
                using var reader = new StreamReader(request.Body, Encoding.UTF8);
                Dictionary<string, string> values;
                try
                {
                    values = ResourceFormat.Flatten(await reader.ReadToEndAsync(ct));
                }
                catch (System.Text.Json.JsonException)
                {
                    return TypedResults.Problem("The body must be a JSON object.", statusCode: StatusCodes.Status400BadRequest);
                }

                return (await h.Handle(new ImportTranslationsCommand(ns.ToLowerInvariant(), lang, values), ct)).ToHttp();
            })
            .RequirePermission(Permissions.Localization.Edit);

        group.MapGet("/stats", (ListQuery list, IListExecutor lists, IQueryHandler<GetStatsQuery, IReadOnlyList<NamespaceStats>> h, CancellationToken ct) =>
                h.Handle(new GetStatsQuery(), ct).ToListHttpAsync(LocalizationLists.Stats, list, lists, ct))
            .RequirePermission(Permissions.Localization.View);
    }
}
