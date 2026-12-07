using System.Threading.RateLimiting;
using Dsp.Gateway;
using Microsoft.AspNetCore.RateLimiting;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

builder.Services.AddReverseProxy()
    .LoadFromConfig(builder.Configuration.GetSection("ReverseProxy"))
    .AddServiceDiscoveryDestinationResolver();

// Per-client rate limits (by bearer subject when present, else by IP). Tune per environment.
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.AddPolicy("default", ctx => RateLimitPartition.GetTokenBucketLimiter(
        ctx.Request.Headers.Authorization.FirstOrDefault() ?? ctx.Connection.RemoteIpAddress?.ToString() ?? "anonymous",
        _ => new TokenBucketRateLimiterOptions { TokenLimit = 100, TokensPerPeriod = 50, ReplenishmentPeriod = TimeSpan.FromSeconds(10), QueueLimit = 0 }));
});

builder.Services.Configure<DevTokenSettings>(builder.Configuration.GetSection("Auth:DevTokens"));

var app = builder.Build();

app.UseSecurityHeaders();

// Video uploads for portal content exceed Kestrel's 30 MB default; raise the limit for that route only.
app.Use(async (context, next) =>
{
    if (context.Request.Path.StartsWithSegments("/api/content/admin/media")
        && context.Features.Get<Microsoft.AspNetCore.Http.Features.IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } limit)
    {
        limit.MaxRequestBodySize = 210L * 1024 * 1024;
    }

    await next();
});
app.UseRateLimiter();

if (app.Environment.IsDevelopment())
{
    app.MapDevTokenEndpoint();
}

app.MapReverseProxy().RequireRateLimiting("default");
app.MapDefaultEndpoints();
app.Run();
