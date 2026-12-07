using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Text.Json;
using Dsp.Contracts.Audit;
using Dsp.Platform.Application.Abstractions;
using Dsp.Platform.Application.Audit;
using Dsp.Platform.Domain;
using Dsp.Platform.Infrastructure.Messaging;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace Dsp.Platform.Infrastructure.Persistence;

/// <summary>
/// Writes the audit log at the source. When a module saves, the records it adds, changes or deletes are described (with
/// old and new values) in an <see cref="AuditRecorded"/> event in the module's outbox, committed in the same transaction:
/// a change is audited if and only if it was saved. The actor comes from the signed-in user (or "system"), the use case
/// from <see cref="IAuditContext"/>.
/// </summary>
internal sealed class AuditInterceptor(IServiceProvider services, string module) : SaveChangesInterceptor
{
    private const int MaxValueLength = 300;
    private const int MaxChanges = 200;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        Capture(eventData.Context);
        return result;
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        Capture(eventData.Context);
        return ValueTask.FromResult(result);
    }

    internal void Capture(DbContext? context)
    {
        if (context is not DspDbContext db)
        {
            return;
        }

        db.ChangeTracker.DetectChanges();
        var changes = db.ChangeTracker.Entries()
            .Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted && IsAudited(e.Metadata.ClrType))
            .Select(Describe)
            .OfType<AuditChange>()
            .Take(MaxChanges)
            .ToList();
        if (changes.Count == 0)
        {
            return; // nothing but infrastructure (outbox, inbox) or derived data
        }

        var audit = services.GetService<IAuditContext>();
        var now = (services.GetService<TimeProvider>() ?? TimeProvider.System).GetUtcNow();
        db.Set<OutboxRecord>().Add(OutboxRecord.For(
            new AuditRecorded(Guid.CreateVersion7(now), now, module, audit?.Action, Actor(), audit?.ClientAddress, Activity.Current?.TraceId.ToString(), changes),
            now));
    }

    private AuditActor Actor()
    {
        var user = services.GetService<ICurrentUser>();
        if (user is not { IsAuthenticated: true })
        {
            return new AuditActor("system", null, null);
        }

        string? id;
        try
        {
            id = user.UserId;
        }
        catch (InvalidOperationException)
        {
            id = null;
        }

        return new AuditActor(user.Kind == UserKind.Staff ? "staff" : user.Kind == UserKind.Citizen ? "citizen" : "unknown", id, user.Name.Values);
    }

    private static bool IsAudited(Type type) =>
        type != typeof(OutboxRecord) && type != typeof(InboxRecord) && type.GetCustomAttribute<NotAuditedAttribute>() is null;

    private static AuditChange? Describe(EntityEntry entry)
    {
        var type = entry.Metadata;
        var ownership = type.FindOwnership();
        var keyProperties = ownership is not null ? ownership.Properties : type.FindPrimaryKey()?.Properties ?? [];
        // A key the database generates is not known yet (EF holds a temporary placeholder): the record's fields identify it.
        var key = keyProperties.Any(p => entry.Property(p.Name).IsTemporary)
            ? string.Empty
            : string.Join("|", keyProperties.Select(p => Text(entry.Property(p.Name).CurrentValue ?? entry.Property(p.Name).OriginalValue, p)));
        var entity = ownership is not null ? $"{ownership.PrincipalEntityType.ClrType.Name}.{type.ClrType.Name}" : type.ClrType.Name;

        var fields = new List<AuditField>();
        if (entry.State != EntityState.Deleted)
        {
            foreach (var property in entry.Properties)
            {
                var meta = property.Metadata;
                if (meta.IsPrimaryKey() || meta.IsForeignKey() || meta.ClrType == typeof(byte[]) || meta.IsConcurrencyToken)
                {
                    continue;
                }

                if (entry.State == EntityState.Added)
                {
                    if (property.CurrentValue is not null)
                    {
                        fields.Add(new AuditField(Name(meta.Name), null, Text(property.CurrentValue, meta)));
                    }
                }
                else if (property.IsModified)
                {
                    var (before, after) = (Text(property.OriginalValue, meta), Text(property.CurrentValue, meta));
                    if (before != after)
                    {
                        fields.Add(new AuditField(Name(meta.Name), before, after));
                    }
                }
            }

            if (entry.State == EntityState.Modified && fields.Count == 0)
            {
                return null; // marked modified, nothing actually changed
            }
        }

        return new AuditChange(entity, key.Length > 0 ? key : null, entry.State.ToString(), fields);
    }

    /// <summary>Backing fields ("_lastReasons") read as their property name ("lastReasons").</summary>
    private static string Name(string name) => name.TrimStart('_');

    /// <summary>The value as stored (through the property's converter, e.g. JSON columns), shortened.</summary>
    private static string? Text(object? value, Microsoft.EntityFrameworkCore.Metadata.IReadOnlyProperty property)
    {
        if (value is not null && property.GetValueConverter() is { } converter)
        {
            try
            {
                value = converter.ConvertToProvider(value);
            }
            catch (Exception e) when (e is InvalidCastException or NotSupportedException or JsonException)
            {
                // fall back to the CLR value
            }
        }

        var text = value switch
        {
            null => null,
            string s => s,
            DateTimeOffset d => d.ToString("O", CultureInfo.InvariantCulture),
            DateTime d => d.ToString("O", CultureInfo.InvariantCulture),
            IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
            bool b => b ? "true" : "false",
            _ => Serialize(value),
        };
        return text is { Length: > MaxValueLength } ? text[..MaxValueLength] + "…" : text;
    }

    private static string Serialize(object value)
    {
        try
        {
            return JsonSerializer.Serialize(value, value.GetType(), Json);
        }
        catch (NotSupportedException)
        {
            return value.ToString() ?? string.Empty;
        }
    }
}
