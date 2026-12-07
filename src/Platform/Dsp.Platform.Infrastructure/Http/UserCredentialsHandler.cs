using Dsp.Platform.Application.Abstractions;
using Microsoft.Extensions.DependencyInjection;

namespace Dsp.Platform.Infrastructure.Http;

/// <summary>
/// Forwards the signed-in user's token on a module-to-module call made on their behalf, so the called module applies its
/// own authorisation to the same person (no service account with broad rights).
/// </summary>
public sealed class UserCredentialsHandler(IUserCredentials credentials) : DelegatingHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (credentials.AuthorizationHeader is { } header && !request.Headers.Contains("Authorization"))
        {
            request.Headers.TryAddWithoutValidation("Authorization", header);
        }

        return base.SendAsync(request, cancellationToken);
    }
}

public static class UserCredentialsExtensions
{
    public static IHttpClientBuilder ForwardUserCredentials(this IHttpClientBuilder builder)
    {
        builder.Services.AddTransient<UserCredentialsHandler>();
        return builder.AddHttpMessageHandler<UserCredentialsHandler>();
    }
}
