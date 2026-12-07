using System.Collections.Concurrent;
using System.Data;
using System.Data.Common;
using System.Text.Json;
using Dsp.Platform.Application.Abstractions;
using Dsp.Platform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Dsp.Platform.Infrastructure.Messaging;

/// <summary>
/// An integration event waiting to be published, stored in the module's own schema ("{schema}.DspOutbox") and committed in
/// the same transaction as the module's data, so an event is published if and only if the change was saved.
/// </summary>
public sealed class OutboxRecord
{
    public long Id { get; private set; }
    public string MessageType { get; private set; } = null!;
    public string Payload { get; private set; } = null!;
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? SentAt { get; private set; }
    public DateTimeOffset? LockedUntil { get; private set; }
    public int Attempts { get; private set; }
    public string? LastError { get; private set; }

    internal static OutboxRecord For(object message, DateTimeOffset now) => new()
    {
        MessageType = TypeName(message.GetType()),
        Payload = JsonSerializer.Serialize(message, message.GetType(), OutboxJson.Options),
        CreatedAt = now,
    };

    /// <summary>"Namespace.Type, Assembly" (no version), so a redeployed assembly still resolves the type.</summary>
    internal static string TypeName(Type type) => $"{type.FullName}, {type.Assembly.GetName().Name}";
}

internal static class OutboxJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);
}

/// <summary>Wakes a module's dispatcher right after a commit that queued events (polling covers everything else).</summary>
internal static class OutboxSignal
{
    private static readonly ConcurrentDictionary<Type, SemaphoreSlim> Signals = new();

    public static SemaphoreSlim For(Type contextType) => Signals.GetOrAdd(contextType, _ => new SemaphoreSlim(0));

    public static void Notify(Type contextType)
    {
        var signal = For(contextType);
        if (signal.CurrentCount == 0)
        {
            signal.Release();
        }
    }
}

/// <summary>The module's <see cref="IEventBus"/>: stages messages in its own outbox; they are sent once the change is saved.</summary>
internal sealed class OutboxEventBus<TContext>(TContext context, TimeProvider clock) : IEventBus
    where TContext : DspDbContext
{
    public Task PublishAsync<T>(T integrationEvent, CancellationToken cancellationToken = default)
        where T : class
    {
        context.Set<OutboxRecord>().Add(OutboxRecord.For(integrationEvent, clock.GetUtcNow()));
        return Task.CompletedTask;
    }
}

/// <summary>
/// Publishes a module's outbox to RabbitMQ. Several host instances can run it at once: rows are claimed with
/// UPDLOCK/READPAST and a lease, so each message is normally sent once (consumers are idempotent for the rare repeat).
/// </summary>
internal sealed class OutboxDispatcher<TContext>(IServiceScopeFactory scopes, IMessagePublisher bus, TimeProvider clock, ILogger<OutboxDispatcher<TContext>> logger, string module)
    : BackgroundService
    where TContext : DspDbContext
{
    private const int BatchSize = 50;
    private static readonly TimeSpan Lease = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan Idle = TimeSpan.FromSeconds(1);
    private DateTimeOffset _nextCleanup;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var signal = OutboxSignal.For(typeof(TContext));
        while (!stoppingToken.IsCancellationRequested)
        {
            var sent = 0;
            try
            {
                sent = await DispatchBatchAsync(stoppingToken);
                await CleanupAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Outbox dispatch for {Context} failed; retrying", typeof(TContext).Name);
            }

            if (sent < BatchSize)
            {
                try
                {
                    await signal.WaitAsync(Idle, stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
            }
        }
    }

    private async Task<int> DispatchBatchAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TContext>();
        var table = TableName(db);
        var now = clock.GetUtcNow();

        var claimed = await QueryAsync(db, $"""
            WITH batch AS (
                SELECT TOP (@batch) * FROM {table} WITH (ROWLOCK, UPDLOCK, READPAST)
                WHERE SentAt IS NULL AND (LockedUntil IS NULL OR LockedUntil < @now)
                ORDER BY Id)
            UPDATE batch SET LockedUntil = @lease, Attempts = Attempts + 1
            OUTPUT inserted.Id, inserted.MessageType, inserted.Payload;
            """, cancellationToken, ("@batch", BatchSize), ("@now", now), ("@lease", now + Lease));

        foreach (var (id, typeName, payload) in claimed)
        {
            try
            {
                var type = Type.GetType(typeName, throwOnError: true)!;
                var message = JsonSerializer.Deserialize(payload, type, OutboxJson.Options)!;
                // Stable message id: a republish after a crash is recognised as a duplicate by the receivers' inbox.
                await bus.PublishAsync(message, $"{module}:{id}", cancellationToken);
                await ExecuteAsync(db, $"UPDATE {table} SET SentAt = @now, LockedUntil = NULL, LastError = NULL WHERE Id = @id",
                    cancellationToken, ("@now", clock.GetUtcNow()), ("@id", id));
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Publishing outbox message {Id} ({Type}) failed; will retry", id, typeName);
                await ExecuteAsync(db, $"UPDATE {table} SET LastError = @error, LockedUntil = DATEADD(second, CASE WHEN Attempts > 6 THEN 300 ELSE POWER(2, Attempts) END, SYSDATETIMEOFFSET()) WHERE Id = @id",
                    cancellationToken, ("@error", ex.Message.Length > 1900 ? ex.Message[..1900] : ex.Message), ("@id", id));
            }
        }

        return claimed.Count;
    }

    /// <summary>Keeps a week of sent messages for diagnosis.</summary>
    private async Task CleanupAsync(CancellationToken cancellationToken)
    {
        if (clock.GetUtcNow() < _nextCleanup)
        {
            return;
        }

        _nextCleanup = clock.GetUtcNow().AddHours(1);
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TContext>();
        await ExecuteAsync(db, $"DELETE FROM {TableName(db)} WHERE SentAt < @cutoff", cancellationToken, ("@cutoff", clock.GetUtcNow().AddDays(-7)));
    }

    private static string TableName(DbContext db)
    {
        var entity = db.Model.FindEntityType(typeof(OutboxRecord))!;
        return $"[{entity.GetSchema() ?? "dbo"}].[{entity.GetTableName()}]";
    }

    private static async Task<List<(long Id, string Type, string Payload)>> QueryAsync(DbContext db, string sql, CancellationToken ct, params (string Name, object Value)[] parameters)
    {
        var rows = new List<(long, string, string)>();
        await using var command = await CommandAsync(db, sql, ct, parameters);
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            rows.Add((reader.GetInt64(0), reader.GetString(1), reader.GetString(2)));
        }

        return [.. rows.OrderBy(r => r.Item1)];
    }

    private static async Task ExecuteAsync(DbContext db, string sql, CancellationToken ct, params (string Name, object Value)[] parameters)
    {
        await using var command = await CommandAsync(db, sql, ct, parameters);
        await command.ExecuteNonQueryAsync(ct);
    }

    private static async Task<DbCommand> CommandAsync(DbContext db, string sql, CancellationToken ct, (string Name, object Value)[] parameters)
    {
        var connection = db.Database.GetDbConnection();
        if (connection.State != ConnectionState.Open)
        {
            await connection.OpenAsync(ct);
        }

        var command = connection.CreateCommand();
        command.CommandText = sql;
        foreach (var (name, value) in parameters)
        {
            var parameter = command.CreateParameter();
            parameter.ParameterName = name;
            parameter.Value = value;
            command.Parameters.Add(parameter);
        }

        return command;
    }
}
