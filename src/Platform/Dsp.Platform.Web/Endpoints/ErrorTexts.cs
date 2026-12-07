using System.Net.Http.Json;
using Dsp.Platform.Domain;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;

namespace Dsp.Platform.Web.Endpoints;

/// <summary>
/// Error messages in the reader's language: the Localization "errors" namespace (translatable in the back office,
/// seeded from src/Web/locales/errors), read over HTTP and cached for a minute per language.
/// </summary>
public interface IErrorTexts
{
    Task<IReadOnlyDictionary<string, string>> GetAsync(string language, CancellationToken cancellationToken);
}

internal sealed class ErrorTexts(IHttpClientFactory httpClientFactory, IMemoryCache cache, ILogger<ErrorTexts> logger) : IErrorTexts
{
    private static readonly IReadOnlyDictionary<string, string> None = new Dictionary<string, string>();

    public async Task<IReadOnlyDictionary<string, string>> GetAsync(string language, CancellationToken cancellationToken)
    {
        var key = $"dsp:error-texts:{language}";
        if (cache.TryGetValue(key, out IReadOnlyDictionary<string, string>? cached) && cached is not null)
        {
            return cached;
        }

        try
        {
            var texts = await httpClientFactory.CreateClient(LocalizationExtensions.ClientName)
                .GetFromJsonAsync<Dictionary<string, string>>($"/api/localization/resources/errors/{Uri.EscapeDataString(language)}", cancellationToken);
            IReadOnlyDictionary<string, string> result = texts ?? new Dictionary<string, string>();
            cache.Set(key, result, TimeSpan.FromMinutes(1));
            return result;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
        {
            // The English text in the code is the fallback: an error is never lost for want of a translation.
            logger.LogWarning(ex, "Error texts ({Language}) could not be read from the Localization module", language);
            cache.Set(key, None, TimeSpan.FromSeconds(15));
            return None;
        }
    }
}

/// <summary>Writes a problem response whose messages are translated into the reader's language when they are rendered.</summary>
internal sealed class LocalizedProblem(Error error) : Microsoft.AspNetCore.Http.IResult
{
    public async Task ExecuteAsync(Microsoft.AspNetCore.Http.HttpContext httpContext)
    {
        // Read from the request: the exception handler runs outside the middleware that sets the reader's language.
        Dsp.Platform.Domain.Localization.RequestLanguage.Set(httpContext.Request.Headers.AcceptLanguage.ToString());
        var texts = httpContext.RequestServices.GetService(typeof(IErrorTexts)) is IErrorTexts source
            ? await source.GetAsync(Dsp.Platform.Domain.Localization.RequestLanguage.Current, httpContext.RequestAborted)
            : null;

        string Say(Message m) => m.Format(m.Key.Length > 0 && texts is not null && texts.TryGetValue(m.Key, out var template) ? template : null);

        var translated = error;
        if (error.Text is { } text)
        {
            translated = translated with { Description = Say(text) };
        }

        if (error.FieldMessages is { } fields)
        {
            translated = translated with { Details = fields.ToDictionary(f => f.Key, f => f.Value.Select(Say).ToArray(), StringComparer.Ordinal) };
        }

        await ResultExtensions.Render(translated).ExecuteAsync(httpContext);
    }
}
