using System.Text.Json.Serialization;
using Dsp.Platform.Application.Audit;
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
}
