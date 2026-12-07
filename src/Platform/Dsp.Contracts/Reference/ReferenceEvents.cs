namespace Dsp.Contracts.Reference;

/// <summary>A reference list changed (items added, relabelled, activated or deactivated). Caches of the list can be dropped.</summary>
public sealed record ReferenceListChanged(string ListCode, int Version, DateTimeOffset ChangedAt);
