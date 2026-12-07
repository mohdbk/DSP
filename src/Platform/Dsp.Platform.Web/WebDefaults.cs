using System.Text.Json.Serialization;
using Dsp.Platform.Application.Audit;
using Dsp.Platform.Domain;
using Dsp.Platform.Domain.Localization;
using Dsp.Platform.Web.Auth;
using Dsp.Platform.Web.Endpoints;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Scalar.AspNetCore;

namespace Dsp.Platform.Web;

public static class WebDefaults
{
    /// <summary>HTTP conventions shared by every DSP API: auth, problem details, JSON, OpenAPI, endpoint modules.</summary>
    public static IHostApplicationBuilder AddDspWebDefaults(this IHostApplicationBuilder builder, System.Reflection.Assembly apiAssembly)
    {
        builder.AddDspWebDefaults();
        builder.Services.AddEndpointModules(apiAssembly);
        return builder;
    }

    /// <summary>HTTP conventions shared by every DSP host; each module adds its own endpoint modules.</summary>
    public static IHostApplicationBuilder AddDspWebDefaults(this IHostApplicationBuilder builder)
    {
        builder.AddDspAuthentication();

        var languages = (builder.Configuration.GetSection(LanguageSettings.SectionName).Get<LanguageSettings>() ?? new LanguageSettings()).Normalize();
        builder.Services.AddDspLanguages(languages); // database-managed via the Localization service; config is the fallback

        builder.Services.AddProblemDetails(o => o.CustomizeProblemDetails = ctx =>
            ctx.ProblemDetails.Extensions["traceId"] = ctx.HttpContext.TraceIdentifier);
        builder.Services.AddExceptionHandler<UnhandledExceptionHandler>();
        builder.Services.AddMemoryCache();
        // Unreadable bodies and parameters reach UnhandledExceptionHandler (a 400 with the field) in every environment.
        builder.Services.Configure<Microsoft.AspNetCore.Routing.RouteHandlerOptions>(o => o.ThrowOnBadRequest = true);
        builder.Services.AddSingleton<IErrorTexts, ErrorTexts>();

        builder.Services.ConfigureHttpJsonOptions(o =>
            o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

        builder.Services.AddOpenApi();
        return builder;
    }

    public static WebApplication UseDspWebDefaults(this WebApplication app)
    {
        app.UseExceptionHandler();
        app.UseStatusCodePages();

        if (app.Environment.IsDevelopment())
        {
            app.MapOpenApi();
            app.MapScalarApiReference();
        }

        // The audit log records where a change came from: the first forwarded address when the request came through the
        // gateway (which must set X-Forwarded-For itself, overwriting what the client sent), otherwise the connection's.
        app.Use((context, next) =>
        {
            if (context.RequestServices.GetService<IAuditContext>() is { } audit)
            {
                var forwarded = context.Request.Headers["X-Forwarded-For"].ToString().Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
                audit.ClientAddress = forwarded is { Length: <= 64 } ? forwarded : context.Connection.RemoteIpAddress?.ToString();
            }

            return next(context);
        });

        // Lists sort localized names in the reader's language (sent by the apps as Accept-Language).
        app.Use((context, next) =>
        {
            RequestLanguage.Set(context.Request.Headers.AcceptLanguage.ToString());
            return next(context);
        });

        app.UseAuthentication();
        app.UseAuthorization();
        app.MapEndpointModules();
        return app;
    }
}

internal sealed class UnhandledExceptionHandler(IProblemDetailsService problemDetails, IHostEnvironment environment, ILogger<UnhandledExceptionHandler> logger)
    : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        // A body or parameter that cannot be read (malformed JSON, "abc" for a number) is the caller's mistake: 400 with
        // the field it concerns, in the reader's language, not a 500.
        if (exception is BadHttpRequestException bad)
        {
            logger.LogInformation("Bad request for {Method} {Path}: {Message}", httpContext.Request.Method, httpContext.Request.Path, bad.Message);
            var field = (bad.InnerException as System.Text.Json.JsonException)?.Path is { } path ? FieldPath(path) : null;
            var error = field is { Length: > 0 }
                ? Error.Invalid("Request.BadValue", field, RequestMessages.BadValue)
                : Error.Invalid("Request.Malformed", RequestMessages.Malformed, new Dictionary<string, Message[]>());
            if (bad.StatusCode != StatusCodes.Status400BadRequest)
            {
                error = Error.Invalid("Request.Rejected", bad.StatusCode == StatusCodes.Status413PayloadTooLarge ? RequestMessages.TooLarge : RequestMessages.Malformed); // status kept below
            }

            httpContext.Response.StatusCode = bad.StatusCode;
            if (bad.StatusCode == StatusCodes.Status400BadRequest)
            {
                await error.ToProblem().ExecuteAsync(httpContext);
                return true;
            }

            return await problemDetails.TryWriteAsync(new ProblemDetailsContext
            {
                HttpContext = httpContext,
                Exception = exception,
                ProblemDetails = { Title = "Bad request", Status = bad.StatusCode, Detail = bad.Message },
            });
        }

        logger.LogError(exception, "Unhandled exception for {Method} {Path}", httpContext.Request.Method, httpContext.Request.Path);
        httpContext.Response.StatusCode = StatusCodes.Status500InternalServerError;

        // Never leak exception details outside Development; the traceId correlates with logs/traces.
        var context = new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = { Title = "An unexpected error occurred.", Status = StatusCodes.Status500InternalServerError },
        };

        if (environment.IsDevelopment())
        {
            context.ProblemDetails.Detail = $"{exception.GetType().Name}: {exception.GetBaseException().Message}";
        }

        return await problemDetails.TryWriteAsync(context);
    }

    /// <summary>"$.fees.summary.currency" / "$.items[0].name" → "fees/summary/currency" / "items/0/name".</summary>
    private static string FieldPath(string jsonPath) =>
        string.Join('/', jsonPath.TrimStart('$').Replace("[", ".", StringComparison.Ordinal).Replace("]", string.Empty, StringComparison.Ordinal)
            .Replace("'", string.Empty, StringComparison.Ordinal)
            .Split('.', StringSplitOptions.RemoveEmptyEntries));
}

internal static class RequestMessages
{
    public static readonly Message Malformed = new("request.malformed", "The request could not be read. Check the details and try again.");
    public static readonly Message BadValue = new("request.badValue", "This value is not in the expected format.");
    public static readonly Message TooLarge = new("request.tooLarge", "What you sent is too large. Choose a smaller file or send less at a time.");
}
