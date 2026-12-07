using Dsp.Access.Domain.Roles;
using Dsp.Contracts.Access;
using Dsp.Platform.Application.Abstractions;
using Dsp.Platform.Application.Messaging;
using Dsp.Platform.Domain;
using Dsp.Platform.Domain.Localization;

namespace Dsp.Access.Application.Roles;

public sealed record CreateRoleCommand(RoleInput Input) : ICommand<RoleDto>;

internal sealed class CreateRoleHandler(
    IAccessRepository repository, ICurrentUser user, IEventBus bus, IUnitOfWork unitOfWork, TimeProvider clock, LanguageSettings languages)
    : ICommandHandler<CreateRoleCommand, RoleDto>
{
    public async Task<Result<RoleDto>> Handle(CreateRoleCommand command, CancellationToken cancellationToken)
    {
        var code = (command.Input.Code ?? string.Empty).Trim().ToLowerInvariant();
        if (code.Length > 0 && await repository.RoleCodeExistsAsync(code, cancellationToken))
        {
            return AccessErrors.DuplicateCode(code);
        }

        var now = clock.GetUtcNow();
        var role = Role.Create(code, command.Input.Name.OrEmpty(), command.Input.Description,
            command.Input.Permissions ?? [], AccessMapping.KnownPermissions, languages.RequiredCodes, isSystem: false, user.UserId, now);
        if (role.IsFailure)
        {
            return role.Error;
        }

        repository.AddRole(role.Value);
        await bus.PublishAsync(new AccessChanged(now), cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return role.Value.ToDto(0);
    }
}

public sealed record UpdateRoleCommand(Guid Id, RoleInput Input) : ICommand<RoleDto>;

internal sealed class UpdateRoleHandler(
    IAccessRepository repository, ICurrentUser user, IEventBus bus, IUnitOfWork unitOfWork, TimeProvider clock, LanguageSettings languages)
    : ICommandHandler<UpdateRoleCommand, RoleDto>
{
    public async Task<Result<RoleDto>> Handle(UpdateRoleCommand command, CancellationToken cancellationToken)
    {
        var role = await repository.GetRoleAsync(command.Id, cancellationToken);
        if (role is null)
        {
            return AccessErrors.RoleNotFound(command.Id);
        }

        if (command.Input.Code is { Length: > 0 } code && !string.Equals(code.Trim(), role.Code, StringComparison.OrdinalIgnoreCase))
        {
            return Error.Validation("Access.CodeImmutable", "A role's code cannot be changed.",
                new Dictionary<string, string[]> { ["code"] = ["A role's code cannot be changed."] });
        }

        var now = clock.GetUtcNow();
        var result = role.Update(command.Input.Name.OrEmpty(), command.Input.Description,
            command.Input.Permissions ?? [], AccessMapping.KnownPermissions, languages.RequiredCodes, user.UserId, now);
        if (result.IsFailure)
        {
            return result.Error;
        }

        await bus.PublishAsync(new AccessChanged(now), cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        var counts = await repository.CountAssignmentsByRoleAsync(cancellationToken);
        return role.ToDto(counts.GetValueOrDefault(role.Id));
    }
}

public sealed record DeleteRoleCommand(Guid Id) : ICommand<Unit>;

internal sealed class DeleteRoleHandler(IAccessRepository repository, IEventBus bus, IUnitOfWork unitOfWork, TimeProvider clock)
    : ICommandHandler<DeleteRoleCommand, Unit>
{
    public async Task<Result<Unit>> Handle(DeleteRoleCommand command, CancellationToken cancellationToken)
    {
        var role = await repository.GetRoleAsync(command.Id, cancellationToken);
        if (role is null)
        {
            return AccessErrors.RoleNotFound(command.Id);
        }

        var deletable = role.EnsureDeletable();
        if (deletable.IsFailure)
        {
            return deletable.Error;
        }

        await repository.RemoveAssignmentsForRoleAsync(role.Id, cancellationToken);
        repository.RemoveRole(role);
        await bus.PublishAsync(new AccessChanged(clock.GetUtcNow()), cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Unit.Value;
    }
}

public sealed record CreateAssignmentCommand(AssignmentInput Input) : ICommand<AssignmentDto>;

internal sealed class CreateAssignmentHandler(IAccessRepository repository, ICurrentUser user, IEventBus bus, IUnitOfWork unitOfWork, TimeProvider clock)
    : ICommandHandler<CreateAssignmentCommand, AssignmentDto>
{
    public async Task<Result<AssignmentDto>> Handle(CreateAssignmentCommand command, CancellationToken cancellationToken)
    {
        var input = command.Input;
        var role = await repository.GetRoleAsync(input.RoleId, cancellationToken);
        if (role is null)
        {
            return AccessErrors.RoleNotFound(input.RoleId);
        }

        var now = clock.GetUtcNow();
        var assignment = RoleAssignment.Create(role.Id, input.PrincipalType, input.PrincipalId ?? string.Empty, input.PrincipalName, user.UserId, now);
        if (assignment.IsFailure)
        {
            return assignment.Error;
        }

        if (await repository.AssignmentExistsAsync(role.Id, assignment.Value.PrincipalType, assignment.Value.PrincipalId, cancellationToken))
        {
            return AccessErrors.DuplicateAssignment;
        }

        repository.AddAssignment(assignment.Value);
        await bus.PublishAsync(new AccessChanged(now), cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return assignment.Value.ToDto(role.Code);
    }
}

public sealed record DeleteAssignmentCommand(Guid Id) : ICommand<Unit>;

internal sealed class DeleteAssignmentHandler(IAccessRepository repository, IEventBus bus, IUnitOfWork unitOfWork, TimeProvider clock)
    : ICommandHandler<DeleteAssignmentCommand, Unit>
{
    public async Task<Result<Unit>> Handle(DeleteAssignmentCommand command, CancellationToken cancellationToken)
    {
        var assignment = await repository.GetAssignmentAsync(command.Id, cancellationToken);
        if (assignment is null)
        {
            return AccessErrors.AssignmentNotFound(command.Id);
        }

        repository.RemoveAssignment(assignment);
        await bus.PublishAsync(new AccessChanged(clock.GetUtcNow()), cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Unit.Value;
    }
}
