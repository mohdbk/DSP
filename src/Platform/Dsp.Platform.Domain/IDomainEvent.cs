namespace Dsp.Platform.Domain;

/// <summary>Something that happened inside a service's domain. Handled in-process, inside the same transaction.</summary>
public interface IDomainEvent
{
    DateTimeOffset OccurredAt { get; }
}

public abstract record DomainEvent(DateTimeOffset OccurredAt) : IDomainEvent;
