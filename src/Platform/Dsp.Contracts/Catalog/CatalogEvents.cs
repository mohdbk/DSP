namespace Dsp.Contracts.Catalog;

/// <summary>A new version of a service was published.</summary>
public sealed record ServicePublished(Guid ServiceId, int Version, string Code, string Slug, DateTimeOffset PublishedAt);
