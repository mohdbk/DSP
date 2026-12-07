using Dsp.Contracts.Access;
using Dsp.Platform.Web.Auth;
using Dsp.Workflow.Infrastructure.Engine;
using Microsoft.AspNetCore.Authorization;

namespace Dsp.Workflow.Api;

/// <summary>
/// Elsa's own endpoint security is disabled; this middleware applies DSP authentication + permissions to Elsa's REST API:
/// reads → workflows.view, publish/retract → workflows.publish, everything else (create, edit, delete, run) → workflows.design.
/// </summary>
internal sealed class ElsaApiGuard(RequestDelegate next)
{
    private static readonly PathString Prefix = "/" + ElsaSetup.ApiRoutePrefix;

    public async Task InvokeAsync(HttpContext context, IAuthorizationService authorization)
    {
        if (!context.Request.Path.StartsWithSegments(Prefix, StringComparison.OrdinalIgnoreCase))
        {
            await next(context);
            return;
        }

        if (context.User.Identity?.IsAuthenticated != true)
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return;
        }

        var result = await authorization.AuthorizeAsync(context.User, PermissionPolicy.For(RequiredPermission(context.Request)));
        if (!result.Succeeded)
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }

        await next(context);
    }

    private static string RequiredPermission(HttpRequest request)
    {
        var path = request.Path.Value ?? string.Empty;
        if (path.Contains("/publish", StringComparison.OrdinalIgnoreCase) || path.Contains("/retract", StringComparison.OrdinalIgnoreCase))
        {
            return Permissions.Workflows.Publish;
        }

        return HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method)
            ? Permissions.Workflows.View
            : Permissions.Workflows.Design;
    }
}
