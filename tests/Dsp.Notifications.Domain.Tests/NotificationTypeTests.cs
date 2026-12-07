using Dsp.Notifications.Application.Notifications;
using Dsp.Notifications.Domain.Notifications;
using Dsp.Platform.Domain.Localization;

namespace Dsp.Notifications.Domain.Tests;

public sealed class NotificationTypeTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 2, 9, 0, 0, TimeSpan.Zero);
    private static readonly string[] Required = ["ar", "en"];

    private static NotificationTypeData Data(LocalizedText? name = null, string icon = "bell", bool email = true, bool sms = false, LocalizedText? description = null) =>
        new(name ?? LocalizedText.Of(("en", "Reminder"), ("ar", "تذكير")), description, icon, NotificationTone.Info, email, sms);

    [Theory]
    [InlineData("Reminder")]
    [InlineData("permit-expiry")]
    [InlineData("A1")]
    public void Valid_codes_are_accepted(string code) =>
        Assert.True(NotificationType.Create(code, Data(), false, Required, "admin", Now).IsSuccess);

    [Theory]
    [InlineData("")]
    [InlineData("1abc")]
    [InlineData("a")]
    [InlineData("has space")]
    [InlineData("under_score")]
    public void Invalid_codes_are_rejected(string code)
    {
        var result = NotificationType.Create(code, Data(), false, Required, "admin", Now);
        Assert.True(result.IsFailure);
        Assert.Contains("code", result.Error.Details!.Keys);
    }

    [Fact]
    public void Name_is_required_in_every_required_language()
    {
        var result = NotificationType.Create("Reminder", Data(LocalizedText.Of(("en", "Reminder"))), false, Required, "admin", Now);
        Assert.True(result.IsFailure);
        Assert.Contains("name/ar", result.Error.Details!.Keys);
    }

    [Fact]
    public void A_third_required_language_is_enforced()
    {
        var result = NotificationType.Create("Reminder", Data(), false, ["ar", "en", "fr"], "admin", Now);
        Assert.Contains("name/fr", result.Error.Details!.Keys);
    }

    [Fact]
    public void Description_is_optional_but_complete_when_given()
    {
        Assert.True(NotificationType.Create("Reminder", Data(), false, Required, "admin", Now).IsSuccess);
        var partial = NotificationType.Create("Reminder", Data(description: LocalizedText.Of(("en", "Text"))), false, Required, "admin", Now);
        Assert.Contains("description/ar", partial.Error.Details!.Keys);
    }

    [Fact]
    public void Icon_must_come_from_the_vocabulary()
    {
        var result = NotificationType.Create("Reminder", Data(icon: "rocket"), false, Required, "admin", Now);
        Assert.Contains("icon", result.Error.Details!.Keys);
        Assert.All(NotificationType.Icons, icon => Assert.True(NotificationType.Create("Reminder", Data(icon: icon), false, Required, "a", Now).IsSuccess));
    }

    [Fact]
    public void System_types_cannot_be_deleted_but_custom_ones_can()
    {
        var system = NotificationType.Create("Approved", Data(), true, Required, "seed", Now).Value;
        var custom = NotificationType.Create("Reminder", Data(), false, Required, "admin", Now).Value;
        Assert.True(system.EnsureDeletable().IsFailure);
        Assert.True(custom.EnsureDeletable().IsSuccess);
    }

    [Fact]
    public void General_cannot_be_deactivated()
    {
        var general = NotificationType.Create(NotificationType.General, Data(), true, Required, "seed", Now).Value;
        Assert.True(general.Deactivate("admin", Now).IsFailure);
        Assert.True(general.IsActive);
    }

    [Theory]
    [InlineData(true, false, "a@b.ae", "0501234567", true, false)]
    [InlineData(false, true, "a@b.ae", "0501234567", false, true)]
    [InlineData(true, true, null, null, false, false)]
    [InlineData(true, true, "a@b.ae", "", true, false)]
    public void Channels_follow_type_flags_and_available_contacts(bool emailOn, bool smsOn, string? email, string? mobile, bool expectEmail, bool expectSms)
    {
        var type = NotificationType.Create("Reminder", Data(email: emailOn, sms: smsOn), false, Required, "admin", Now).Value;
        Assert.Equal((expectEmail, expectSms), DeliveryChannels.For(type, email, mobile));
    }

    [Fact]
    public async Task Resolver_falls_back_to_General_for_unknown_or_inactive_types()
    {
        var repo = new InMemoryTypes();
        var general = NotificationType.Create(NotificationType.General, Data(), true, Required, "seed", Now).Value;
        var reminder = NotificationType.Create("Reminder", Data(), false, Required, "admin", Now).Value;
        var retired = NotificationType.Create("Retired", Data(), false, Required, "admin", Now).Value;
        retired.Deactivate("admin", Now);
        repo.Add(general); repo.Add(reminder); repo.Add(retired);
        var resolver = new NotificationTypeResolver(repo);

        Assert.Equal("Reminder", (await resolver.ResolveAsync("Reminder", default)).Code);
        Assert.Equal("General", (await resolver.ResolveAsync("Unknown", default)).Code);
        Assert.Equal("General", (await resolver.ResolveAsync("Retired", default)).Code);
        Assert.Equal("General", (await resolver.ResolveAsync(null, default)).Code);
    }

    [Fact]
    public async Task Resolver_has_a_safe_default_before_seeding()
    {
        var type = await new NotificationTypeResolver(new InMemoryTypes()).ResolveAsync("Anything", default);
        Assert.Equal("General", type.Code);
        Assert.True(type.EmailEnabled);
    }

    private sealed class InMemoryTypes : INotificationTypeRepository
    {
        private readonly Dictionary<string, NotificationType> _types = [];

        public Task<NotificationType?> GetAsync(string code, CancellationToken cancellationToken) => Task.FromResult(_types.GetValueOrDefault(code));

        public Task<IReadOnlyList<NotificationType>> ListAsync(bool activeOnly, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<NotificationType>>([.. _types.Values.Where(t => !activeOnly || t.IsActive)]);

        public Task<bool> IsInUseAsync(string code, CancellationToken cancellationToken) => Task.FromResult(false);

        public void Add(NotificationType type) => _types[type.Code] = type;

        public void Remove(NotificationType type) => _types.Remove(type.Code);
    }
}
