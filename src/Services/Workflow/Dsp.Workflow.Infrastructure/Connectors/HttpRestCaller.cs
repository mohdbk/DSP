using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Dsp.Workflow.Application.Abstractions;
using Dsp.Workflow.Domain.Connectors;
using Dsp.Workflow.Domain.Processes;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Dsp.Workflow.Infrastructure.Connectors;

/// <summary>
/// Calls a connector over HTTP. Header values "{secret:Key:Path}" are read from configuration (secrets never live in the
/// database). Answers above 256 KB are refused; a non-JSON answer is kept as a JSON string.
/// </summary>
internal sealed class HttpRestCaller(IHttpClientFactory httpFactory, IConfiguration configuration, ILogger<HttpRestCaller> logger) : IRestCaller
{
    public const string ClientName = "workflow-rest";
    private const int MaxAnswerBytes = 256 * 1024;

    public async Task<RestCallResult> CallAsync(RestConnector connector, RestMethod method, string path, string? body, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(method switch { RestMethod.Post => HttpMethod.Post, RestMethod.Put => HttpMethod.Put, _ => HttpMethod.Get }, connector.UrlFor(path));
        foreach (var (name, value) in connector.Headers)
        {
            request.Headers.TryAddWithoutValidation(name, ResolveSecret(value));
        }

        if (body is not null && method != RestMethod.Get)
        {
            request.Content = new StringContent(body, Encoding.UTF8, "application/json");
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(connector.TimeoutSeconds));
        try
        {
            using var response = await httpFactory.CreateClient(ClientName).SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            var bytes = await ReadLimitedAsync(response.Content, timeout.Token);
            if (bytes is null)
            {
                return new RestCallResult((int)response.StatusCode, null, "The answer is larger than 256 KB.");
            }

            var text = Encoding.UTF8.GetString(bytes);
            string? json = null;
            if (!string.IsNullOrWhiteSpace(text))
            {
                try
                {
                    json = JsonNode.Parse(text)?.ToJsonString();
                }
                catch (JsonException)
                {
                    json = JsonSerializer.Serialize(text.Length > 2000 ? text[..2000] : text);
                }
            }

            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("Connector {Connector} answered {Status} for {Path}", connector.Id, (int)response.StatusCode, path);
            }

            var retryAfter = response.Headers.RetryAfter switch
            {
                { Delta: { } delta } => delta,
                { Date: { } date } => date - DateTimeOffset.UtcNow,
                _ => (TimeSpan?)null,
            };
            return new RestCallResult((int)response.StatusCode, json, response.IsSuccessStatusCode ? null : $"The system answered {(int)response.StatusCode}.")
            {
                RetryAfter = retryAfter,
            };
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Connector {Connector} failed for {Path}", connector.Id, path);
            return new RestCallResult(0, null, ex is TaskCanceledException ? $"No answer within {connector.TimeoutSeconds} seconds." : "The system could not be reached.");
        }
    }

    private static async Task<byte[]?> ReadLimitedAsync(HttpContent content, CancellationToken cancellationToken)
    {
        await using var stream = await content.ReadAsStreamAsync(cancellationToken);
        using var buffer = new MemoryStream();
        var chunk = new byte[16 * 1024];
        int read;
        while ((read = await stream.ReadAsync(chunk, cancellationToken)) > 0)
        {
            if (buffer.Length + read > MaxAnswerBytes)
            {
                return null;
            }

            buffer.Write(chunk, 0, read);
        }

        return buffer.ToArray();
    }

    private string ResolveSecret(string value) =>
        value.StartsWith("{secret:", StringComparison.Ordinal) && value.EndsWith('}')
            ? configuration[value[8..^1]] ?? string.Empty
            : value;
}
