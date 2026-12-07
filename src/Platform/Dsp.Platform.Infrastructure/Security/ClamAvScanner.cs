using System.Buffers;
using System.Buffers.Binary;
using System.Net.Sockets;
using System.Text;
using Dsp.Platform.Application.Security;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Dsp.Platform.Infrastructure.Security;

/// <summary>"Dsp:ClamAv": where clamd listens. Without it, Development accepts files unscanned (with a warning) and every
/// other environment refuses uploads.</summary>
public sealed class ClamAvOptions
{
    public const string SectionName = "Dsp:ClamAv";

    public bool Enabled { get; set; }
    public string Host { get; set; } = "localhost";
    public int Port { get; set; } = 3310;
    public int TimeoutSeconds { get; set; } = 60;

    /// <summary>
    /// Largest file sent to clamd; must not exceed its StreamMaxLength (25 MB upstream; the DSP container's clamd.conf sets
    /// 210 MB, above the 200 MB video limit). Larger files are refused, never stored unscanned.
    /// </summary>
    public long MaxStreamBytes { get; set; } = 210L * 1024 * 1024;
}

public static class MalwareScanningExtensions
{
    /// <summary>Registers the scanner once per host (modules sharing a host share it).</summary>
    public static IHostApplicationBuilder AddDspMalwareScanning(this IHostApplicationBuilder builder)
    {
        var options = builder.Configuration.GetSection(ClamAvOptions.SectionName).Get<ClamAvOptions>() ?? new ClamAvOptions();
        // Aspire passes the container's endpoint as a connection string ("tcp://host:port").
        if (builder.Configuration.GetConnectionString("clamav") is { Length: > 0 } connection && Uri.TryCreate(connection, UriKind.Absolute, out var uri))
        {
            options.Enabled = true;
            options.Host = uri.Host;
            options.Port = uri.Port;
        }

        builder.Services.TryAddSingleton(options);
        if (options.Enabled)
        {
            builder.Services.TryAddSingleton<IMalwareScanner, ClamAvScanner>();
        }
        else
        {
            var development = builder.Environment.IsDevelopment();
            builder.Services.TryAddSingleton<IMalwareScanner>(sp => new UnconfiguredScanner(development, sp.GetRequiredService<ILogger<UnconfiguredScanner>>()));
        }

        return builder;
    }
}

/// <summary>
/// Talks to clamd over TCP with the INSTREAM command: the file goes in length-prefixed chunks, clamd answers
/// "stream: OK" or "stream: {signature} FOUND". Anything else (connection refused, time-out, size limit, error) is
/// <see cref="ScanVerdict.Unavailable"/>, so nothing is stored unscanned.
/// </summary>
internal sealed class ClamAvScanner(ClamAvOptions options, ILogger<ClamAvScanner> logger) : IMalwareScanner
{
    private const int ChunkSize = 64 * 1024;

    public async Task<ScanResult> ScanAsync(Stream content, string fileName, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(options.TimeoutSeconds));
        try
        {
            using var client = new TcpClient();
            await client.ConnectAsync(options.Host, options.Port, timeout.Token);
            await using var stream = client.GetStream();

            await stream.WriteAsync("zINSTREAM\0"u8.ToArray(), timeout.Token);
            var buffer = ArrayPool<byte>.Shared.Rent(ChunkSize + 4);
            try
            {
                long sent = 0;
                int read;
                while ((read = await content.ReadAsync(buffer.AsMemory(4, ChunkSize), timeout.Token)) > 0)
                {
                    sent += read;
                    if (sent > options.MaxStreamBytes)
                    {
                        logger.LogWarning("{FileName} is larger than the scanner accepts ({Limit} bytes); refused", fileName, options.MaxStreamBytes);
                        return ScanResult.Unavailable;
                    }

                    BinaryPrimitives.WriteUInt32BigEndian(buffer, (uint)read);
                    await stream.WriteAsync(buffer.AsMemory(0, read + 4), timeout.Token);
                }

                await stream.WriteAsync(new byte[4], timeout.Token); // zero-length chunk ends the stream
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(buffer);
            }

            var reply = await ReadReplyAsync(stream, timeout.Token);
            var result = Parse(reply);
            switch (result.Verdict)
            {
                case ScanVerdict.Infected:
                    logger.LogWarning("Malware {Signature} found in {FileName}; upload refused", result.Signature, fileName);
                    break;
                case ScanVerdict.Unavailable:
                    logger.LogError("ClamAV could not scan {FileName}: {Reply}", fileName, reply);
                    break;
            }

            return result;
        }
        catch (Exception e) when (e is SocketException or IOException or OperationCanceledException && !cancellationToken.IsCancellationRequested)
        {
            logger.LogError(e, "ClamAV at {Endpoint} is unreachable; upload of {FileName} refused", $"{options.Host}:{options.Port}", fileName);
            return ScanResult.Unavailable;
        }
    }

    internal static ScanResult Parse(string reply)
    {
        // "stream: OK" | "stream: Eicar-Test-Signature FOUND" | "INSTREAM size limit exceeded. ERROR" | "... ERROR"
        var text = reply.TrimEnd('\0', '\n', ' ');
        if (text.EndsWith(" OK", StringComparison.Ordinal) && !text.Contains("ERROR", StringComparison.Ordinal))
        {
            return ScanResult.Clean;
        }

        if (text.EndsWith(" FOUND", StringComparison.Ordinal))
        {
            var start = text.IndexOf(": ", StringComparison.Ordinal);
            var signature = start < 0 ? text[..^" FOUND".Length] : text[(start + 2)..^" FOUND".Length];
            return new ScanResult(ScanVerdict.Infected, signature.Trim());
        }

        return ScanResult.Unavailable;
    }

    private static async Task<string> ReadReplyAsync(NetworkStream stream, CancellationToken cancellationToken)
    {
        var reply = new MemoryStream();
        var buffer = new byte[256];
        int read;
        while ((read = await stream.ReadAsync(buffer, cancellationToken)) > 0)
        {
            reply.Write(buffer, 0, read);
            if (buffer.AsSpan(0, read).Contains((byte)0))
            {
                break; // replies to z-commands end with NUL
            }
        }

        return Encoding.UTF8.GetString(reply.ToArray());
    }
}

/// <summary>No scanner configured: Development accepts files (with a warning in the log), anywhere else refuses them.</summary>
internal sealed class UnconfiguredScanner(bool development, ILogger<UnconfiguredScanner> logger) : IMalwareScanner
{
    public Task<ScanResult> ScanAsync(Stream content, string fileName, CancellationToken cancellationToken)
    {
        if (development)
        {
            logger.LogWarning("Malware scanning is not configured (Dsp:ClamAv); accepting {FileName} unscanned in Development", fileName);
            return Task.FromResult(ScanResult.Clean);
        }

        logger.LogError("Malware scanning is not configured (Dsp:ClamAv); upload of {FileName} refused", fileName);
        return Task.FromResult(ScanResult.Unavailable);
    }
}
