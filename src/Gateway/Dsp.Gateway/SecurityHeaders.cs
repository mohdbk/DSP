namespace Dsp.Gateway;

internal static class SecurityHeaders
{
    /// <summary>Baseline headers for every API response (UAE IA / OWASP ASVS). The SPAs' own hosts add CSP for HTML.</summary>
    public static IApplicationBuilder UseSecurityHeaders(this IApplicationBuilder app) => app.Use(async (context, next) =>
    {
        var headers = context.Response.Headers;
        headers.XContentTypeOptions = "nosniff";
        headers.XFrameOptions = "DENY";
        headers["Referrer-Policy"] = "no-referrer";
        headers["Cross-Origin-Resource-Policy"] = "same-site";
        headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
        var publicCacheable = context.Request.Path.StartsWithSegments("/api/catalog") || context.Request.Path.StartsWithSegments("/api/localization/resources")
                              || context.Request.Path.StartsWithSegments("/api/localization/languages")
                              || context.Request.Path.StartsWithSegments("/api/content/media") || context.Request.Path.StartsWithSegments("/api/content/hero-slides")
                              || context.Request.Path.StartsWithSegments("/api/notifications/types");
        if (!publicCacheable)
        {
            context.Response.OnStarting(() =>
            {
                context.Response.Headers.CacheControl = "no-store";
                return Task.CompletedTask;
            });
        }
        if (context.Request.IsHttps)
        {
            headers.StrictTransportSecurity = "max-age=31536000; includeSubDomains";
        }

        await next();
    });
}
