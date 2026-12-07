using Dsp.Platform.Domain;

namespace Dsp.Platform.Application.Messaging;

/// <summary>A use case that changes state.</summary>
public interface ICommand<TResponse>;

/// <summary>A use case that only reads state.</summary>
public interface IQuery<TResponse>;

public interface ICommandHandler<in TCommand, TResponse>
    where TCommand : ICommand<TResponse>
{
    Task<Result<TResponse>> Handle(TCommand command, CancellationToken cancellationToken);
}

public interface IQueryHandler<in TQuery, TResponse>
    where TQuery : IQuery<TResponse>
{
    Task<Result<TResponse>> Handle(TQuery query, CancellationToken cancellationToken);
}

/// <summary>Handles a domain event in-process, before the unit of work commits.</summary>
public interface IDomainEventHandler<in TEvent>
    where TEvent : IDomainEvent
{
    Task Handle(TEvent domainEvent, CancellationToken cancellationToken);
}

/// <summary>Response for commands that return nothing.</summary>
public readonly record struct Unit
{
    public static readonly Unit Value;
}
