namespace Dsp.Contracts.Content;

/// <summary>Hero slides were created, edited, reordered, (de)activated or deleted.</summary>
public sealed record HeroSlidesChanged(DateTimeOffset ChangedAt);
