using Dsp.Platform.Application.Abstractions;
using Microsoft.AspNetCore.Http;

namespace Dsp.Platform.Web.Auth;

/// <summary>The current request's Authorization header (flows through async calls, so it works inside HttpClient handlers).</summary>
internal sealed class HttpUserCredentials(IHttpContextAccessor accessor) : IUserCredentials
{
    public string? AuthorizationHeader => accessor.HttpContext?.Request.Headers.Authorization.ToString() is { Length: > 0 } value ? value : null;
}
