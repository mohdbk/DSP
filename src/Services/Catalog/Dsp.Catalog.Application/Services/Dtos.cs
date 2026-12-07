using System.Text.Json;
using Dsp.Catalog.Domain.Services;
using Dsp.Catalog.Domain.Topics;
using Dsp.Platform.Domain.Localization;

namespace Dsp.Catalog.Application.Services;

public sealed record TopicRef(string Slug, LocalizedText Name);

public sealed record FeeSummaryDto(string Type, decimal? Amount, string Currency);

public sealed record ServiceSummaryDto(
    Guid Id, string Code, string Slug, int Version, LocalizedText Name, LocalizedText Summary, TopicRef Topic,
    IReadOnlyList<string> Audiences, FeeSummaryDto FeeSummary, JsonElement? ProcessingTime, IReadOnlyList<string> Channels,
    bool IsMostRequested, string? Icon, string ApplicationMode, DateTimeOffset UpdatedAt);

public sealed record PublishedServiceDto(Guid Id, int Version, DateTimeOffset PublishedAt, bool IsActive, JsonElement Document);

public sealed record ServiceVersionDto(int Version, string State, JsonElement? Document, DateTimeOffset CreatedAt, string CreatedBy, DateTimeOffset? PublishedAt, string? PublishedBy);

public sealed record AdminServiceSummaryDto(Guid Id, string Code, string Slug, LocalizedText Name, TopicRef Topic, bool IsActive,
    int? PublishedVersion, int? DraftVersion, DateTimeOffset UpdatedAt, string UpdatedBy)
{
    /// <summary>Not listed in the catalogue (applied for from elsewhere, e.g. entity registration from the profile).</summary>
    public bool IsHidden { get; init; }
};

public sealed record AdminServiceDto(Guid Id, string Code, string Slug, bool IsActive,
    ServiceVersionDto? Published, ServiceVersionDto? Draft, IReadOnlyList<ServiceVersionDto> Versions);

public sealed record TopicDto(string Slug, LocalizedText Name, string? Icon, int Order, int ServiceCount);

internal static class CatalogMapping
{
    private static JsonElement Parse(string json) => JsonDocument.Parse(json).RootElement.Clone();

    public static ServiceSummaryDto ToSummary(this CatalogService s, IReadOnlyDictionary<string, Topic> topics)
    {
        var document = Parse(s.Published!.Document.Json);
        var topicName = topics.TryGetValue(s.Topic, out var t) ? t.Name : LocalizedText.Of(("en", s.Topic));
        return new ServiceSummaryDto(
            s.Id, s.Code, s.Slug, s.PublishedVersion!.Value, s.Name, s.Summary,
            new TopicRef(s.Topic, topicName),
            [.. s.Audiences.Split('|', StringSplitOptions.RemoveEmptyEntries)],
            new FeeSummaryDto(s.FeeType.ToString().ToLowerInvariant(), s.FeeType == FeeType.None ? null : s.FeeAmount, s.Currency),
            document.TryGetProperty("processingTime", out var pt) ? pt : null,
            document.TryGetProperty("channels", out var ch) && ch.ValueKind == JsonValueKind.Array ? [.. ch.EnumerateArray().Select(c => c.GetString()!)] : [],
            s.IsMostRequested, s.Icon, s.ApplicationMode.ToString().ToLowerInvariant(), s.PublishedAt ?? s.UpdatedAt);
    }

    public static PublishedServiceDto ToPublished(this CatalogService s) =>
        new(s.Id, s.PublishedVersion!.Value, s.Published!.PublishedAt!.Value, s.IsActive, Parse(s.Published.Document.Json));

    public static ServiceVersionDto ToDto(this ServiceVersion v, bool includeDocument) =>
        new(v.Version, v.State.ToString(), includeDocument ? Parse(v.Document.Json) : null, v.CreatedAt, v.CreatedBy, v.PublishedAt, v.PublishedBy);

    public static AdminServiceSummaryDto ToAdminSummary(this CatalogService s, IReadOnlyDictionary<string, Topic> topics) =>
        new(s.Id, s.Code, s.Slug, s.Name, new TopicRef(s.Topic, topics.TryGetValue(s.Topic, out var t) ? t.Name : LocalizedText.Of(("en", s.Topic))),
            s.IsActive, s.PublishedVersion, s.Draft?.Version, s.UpdatedAt, s.UpdatedBy) { IsHidden = s.IsHidden };

    public static AdminServiceDto ToAdmin(this CatalogService s) =>
        new(s.Id, s.Code, s.Slug, s.IsActive, s.Published?.ToDto(true), s.Draft?.ToDto(true),
            [.. s.Versions.OrderByDescending(v => v.Version).Select(v => v.ToDto(false))]);
}
