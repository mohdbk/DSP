using System.Text.Json;
using Dsp.Contracts.Audit;
using Dsp.Platform.Application.Abstractions;
using Dsp.Platform.Application.Audit;
using Dsp.Platform.Application.Messaging;
using Dsp.Platform.Domain;
using Dsp.Platform.Domain.Localization;
using Dsp.Platform.Infrastructure.Messaging;
using Dsp.Platform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Dsp.Platform.Tests;

public sealed class AuditTests
{
    [Fact]
    public void A_command_is_named_after_its_module_and_type()
    {
        Assert.Equal("platform.complete-task", AuditingCommandHandler<CompleteTaskCommand, Unit>.ActionName(typeof(CompleteTaskCommand)));
    }

    [Fact]
    public async Task The_outer_command_names_the_change_and_the_name_is_cleared_afterwards()
    {
        var audit = new AuditContext();
        var seen = new List<string?>();
        var inner = new Inner(() => seen.Add(audit.Action));
        var handler = new AuditingCommandHandler<CompleteTaskCommand, Unit>(inner, audit);

        await handler.Handle(new CompleteTaskCommand(), CancellationToken.None);
        audit.Action = "platform.outer";
        await handler.Handle(new CompleteTaskCommand(), CancellationToken.None);

        Assert.Equal(["platform.complete-task", "platform.outer"], seen);
        Assert.Equal("platform.outer", audit.Action);
    }

    [Fact]
    public void A_saved_change_is_described_in_the_outbox_with_who_what_and_old_and_new_values()
    {
        var (db, interceptor) = Create(new User(UserKind.Staff, "officer-1", "Fatima"), action: "platform.rename-thing");
        var thing = new Thing { Id = Guid.NewGuid(), Name = "Old", Notes = "same" };
        db.Attach(thing);
        thing.Name = "New";
        db.Add(new Thing { Id = Guid.NewGuid(), Name = "Second" });
        db.Add(new Hidden { Id = 1 });

        interceptor.Capture(db);

        var entry = Single(db);
        Assert.Equal("platform", entry.Module);
        Assert.Equal("platform.rename-thing", entry.Action);
        Assert.Equal("staff", entry.Actor.Kind);
        Assert.Equal("officer-1", entry.Actor.Id);
        Assert.Equal("Fatima", entry.Actor.Name!["en"]);
        Assert.Equal(2, entry.Changes.Count); // the [NotAudited] record is left out

        var modified = entry.Changes.Single(c => c.Operation == "Modified");
        Assert.Equal(("Thing", thing.Id.ToString()), (modified.Entity, modified.Key));
        var field = Assert.Single(modified.Fields); // unchanged values are not listed
        Assert.Equal(("Name", "Old", "New"), (field.Name, field.Old, field.New));

        var added = entry.Changes.Single(c => c.Operation == "Added");
        Assert.Contains(added.Fields, f => f is { Name: "Name", Old: null, New: "Second" });
    }

    [Fact]
    public void Changes_without_a_signed_in_user_are_made_by_the_system_and_nothing_is_recorded_when_nothing_changed()
    {
        var (db, interceptor) = Create(user: null, action: null);
        var thing = new Thing { Id = Guid.NewGuid(), Name = "Same" };
        db.Attach(thing);
        db.Entry(thing).State = EntityState.Modified; // marked, but no value differs

        interceptor.Capture(db);
        Assert.Empty(db.ChangeTracker.Entries<OutboxRecord>());

        db.Remove(thing);
        interceptor.Capture(db);
        var entry = Single(db);
        Assert.Equal("system", entry.Actor.Kind);
        Assert.Null(entry.Actor.Id);
        Assert.Equal("Deleted", Assert.Single(entry.Changes).Operation);
    }

    [Fact]
    public void A_key_the_database_generates_is_left_out_and_converted_values_are_recorded_as_stored()
    {
        var (db, interceptor) = Create(user: null, action: null);
        db.Add(new Generated { Name = "عربي", Tags = ["a", "b"] });

        interceptor.Capture(db);

        var change = Assert.Single(Single(db).Changes);
        Assert.Null(change.Key); // not EF's temporary placeholder
        Assert.Contains(change.Fields, f => f is { Name: "Name", New: "عربي" });
        Assert.Contains(change.Fields, f => f is { Name: "Tags", New: "a,b" });
    }

    private static AuditRecorded Single(TestContext db)
    {
        var record = Assert.Single(db.ChangeTracker.Entries<OutboxRecord>()).Entity;
        Assert.StartsWith(typeof(AuditRecorded).FullName!, record.MessageType);
        return JsonSerializer.Deserialize<AuditRecorded>(record.Payload, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
    }

    private static (TestContext Db, AuditInterceptor Interceptor) Create(ICurrentUser? user, string? action)
    {
        var services = new ServiceCollection();
        if (user is not null)
        {
            services.AddSingleton(user);
        }

        services.AddSingleton<IAuditContext>(new AuditContext { Action = action });
        var provider = services.BuildServiceProvider();
        var options = new DbContextOptionsBuilder<TestContext>().UseSqlServer("Server=unused;Database=unused").Options; // never connects
        return (new TestContext(options), new AuditInterceptor(provider, "platform"));
    }

    public sealed record CompleteTaskCommand : ICommand<Unit>;

    private sealed class Inner(Action onHandle) : ICommandHandler<CompleteTaskCommand, Unit>
    {
        public Task<Result<Unit>> Handle(CompleteTaskCommand command, CancellationToken cancellationToken)
        {
            onHandle();
            return Task.FromResult(Result.Success(Unit.Value));
        }
    }

    private sealed class User(UserKind kind, string id, string name) : ICurrentUser
    {
        public bool IsAuthenticated => true;
        public UserKind Kind => kind;
        public string UserId => id;
        public string? EmiratesId => null;
        public string? Email => null;
        public LocalizedText Name => LocalizedText.Of(("en", name));
        public IReadOnlyList<string> Groups => [];
    }

    public sealed class Thing
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = "";
        public string? Notes { get; set; }
    }

    public sealed class Generated
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
        public List<string> Tags { get; set; } = [];
    }

    [NotAudited]
    public sealed class Hidden
    {
        public int Id { get; set; }
    }

    public sealed class TestContext(DbContextOptions<TestContext> options) : DspDbContext(options, new NoEvents())
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);
            modelBuilder.Entity<Thing>();
            modelBuilder.Entity<Hidden>().Property(h => h.Id).ValueGeneratedNever();
            modelBuilder.Entity<Generated>().Property(g => g.Tags).HasConversion(
                tags => string.Join(",", tags),
                text => text.Split(',', StringSplitOptions.None).ToList(),
                new Microsoft.EntityFrameworkCore.ChangeTracking.ValueComparer<List<string>>((a, b) => a!.SequenceEqual(b!), t => t.Count, t => t.ToList()));
        }
    }

    private sealed class NoEvents : IDomainEventDispatcher
    {
        public Task DispatchAsync(IEnumerable<IDomainEvent> domainEvents, CancellationToken cancellationToken) => Task.CompletedTask;
    }
}
