using Dsp.Access.Domain.Staff;
using Dsp.Platform.Application.Abstractions;
using Dsp.Platform.Application.Lists;
using Dsp.Platform.Application.Messaging;
using Dsp.Platform.Domain;
using Dsp.Platform.Domain.Localization;

namespace Dsp.Access.Application.Staff;

public interface IStaffRepository
{
    Task<StaffMember?> GetAsync(Guid id, CancellationToken cancellationToken);
    Task<StaffMember?> FindByUserIdAsync(string userId, CancellationToken cancellationToken);
    Task<IReadOnlyList<StaffMember>> ListAsync(CancellationToken cancellationToken);
    void Add(StaffMember member);
}

public sealed record StaffMemberDto(
    Guid Id, string UserId, LocalizedText Name, string? Email, IReadOnlyList<string> Groups, StaffSource Source, bool IsActive,
    DateTimeOffset CreatedAt, string CreatedBy, DateTimeOffset? LastSeenAt);

public sealed record StaffMemberInput(string? UserId, LocalizedText? Name, string? Email);

public sealed record StaffActiveInput(bool IsActive);

internal static class StaffMapping
{
    public static StaffMemberDto ToDto(this StaffMember s) =>
        new(s.Id, s.UserId, s.Name, s.Email, [.. s.Groups], s.Source, s.IsActive, s.CreatedAt, s.CreatedBy, s.LastSeenAt);
}

public static class StaffErrors
{
    public static Error NotFound(Guid id) => Error.NotFound("Access.StaffNotFound", $"Staff member '{id}' was not found.");

    public static Error Duplicate(string userId) => Error.Conflict("Access.DuplicateStaff", $"'{userId}' is already in the staff directory.");
}

/// <summary>Sortable / filterable fields of the staff directory. Pickers ask for <c>f.isActive=true</c> and search.</summary>
public static class StaffLists
{
    public static readonly ListSpec<StaffMemberDto> Members = new ListSpec<StaffMemberDto>()
        .Search((q, text) => q.Where(s => s.UserId.Contains(text, StringComparison.OrdinalIgnoreCase)
            || (s.Email != null && s.Email.Contains(text, StringComparison.OrdinalIgnoreCase))
            || s.Name.Values.Values.Any(v => v.Contains(text, StringComparison.OrdinalIgnoreCase))))
        .Sort("name", s => RequestLanguage.Pick(s.Name))
        .Sort("userId", s => s.UserId)
        .Sort("lastSeenAt", s => s.LastSeenAt)
        .Sort("createdAt", s => s.CreatedAt)
        .DefaultSort("name")
        .FilterBool("isActive", s => s.IsActive)
        .FilterEnum("source", (StaffMemberDto s) => s.Source)
        .Filter("group", (q, values) => q.Where(s => s.Groups.Any(g => values.Contains(g, StringComparer.OrdinalIgnoreCase))))
        .Filter("userId", (q, values) => q.Where(s => values.Contains(s.UserId, StringComparer.OrdinalIgnoreCase)))
        .Facet("source", s => s.Source);
}

public sealed record ListStaffQuery : IQuery<IReadOnlyList<StaffMemberDto>>;

internal sealed class ListStaffHandler(IStaffRepository repository) : IQueryHandler<ListStaffQuery, IReadOnlyList<StaffMemberDto>>
{
    public async Task<Result<IReadOnlyList<StaffMemberDto>>> Handle(ListStaffQuery query, CancellationToken cancellationToken) =>
        (await repository.ListAsync(cancellationToken)).Select(s => s.ToDto()).ToList();
}

/// <summary>
/// Records the signed-in staff member in the directory (called when the back office loads their access). Saves only
/// when something changed or they were last seen a while ago.
/// </summary>
public sealed record RecordStaffSignInCommand : ICommand<Unit>;

internal sealed class RecordStaffSignInHandler(IStaffRepository repository, ICurrentUser user, IUnitOfWork unitOfWork, TimeProvider clock)
    : ICommandHandler<RecordStaffSignInCommand, Unit>
{
    public async Task<Result<Unit>> Handle(RecordStaffSignInCommand command, CancellationToken cancellationToken)
    {
        if (user.Kind != UserKind.Staff || StaffMember.NormalizeId(user.UserId) is not { } userId)
        {
            return Unit.Value;
        }

        var now = clock.GetUtcNow();
        var member = await repository.FindByUserIdAsync(userId, cancellationToken);
        if (member is null)
        {
            var created = StaffMember.FromSignIn(userId, user.Name, user.Email, user.Groups, now);
            if (created.IsFailure)
            {
                return created.Error;
            }

            repository.Add(created.Value);
        }
        else if (!member.SignedIn(user.Name, user.Email, user.Groups, now))
        {
            return Unit.Value;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Unit.Value;
    }
}

public sealed record AddStaffMemberCommand(StaffMemberInput Input) : ICommand<StaffMemberDto>;

internal sealed class AddStaffMemberHandler(IStaffRepository repository, ICurrentUser user, IUnitOfWork unitOfWork, TimeProvider clock, LanguageSettings languages)
    : ICommandHandler<AddStaffMemberCommand, StaffMemberDto>
{
    public async Task<Result<StaffMemberDto>> Handle(AddStaffMemberCommand command, CancellationToken cancellationToken)
    {
        var member = StaffMember.Add(command.Input.UserId ?? string.Empty, command.Input.Name ?? LocalizedText.Empty, command.Input.Email, user.UserId, clock.GetUtcNow(), languages.RequiredCodes);
        if (member.IsFailure)
        {
            return member.Error;
        }

        if (await repository.FindByUserIdAsync(member.Value.UserId, cancellationToken) is not null)
        {
            return StaffErrors.Duplicate(member.Value.UserId);
        }

        repository.Add(member.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return member.Value.ToDto();
    }
}

public sealed record UpdateStaffMemberCommand(Guid Id, StaffMemberInput Input) : ICommand<StaffMemberDto>;

internal sealed class UpdateStaffMemberHandler(IStaffRepository repository, IUnitOfWork unitOfWork, LanguageSettings languages) : ICommandHandler<UpdateStaffMemberCommand, StaffMemberDto>
{
    public async Task<Result<StaffMemberDto>> Handle(UpdateStaffMemberCommand command, CancellationToken cancellationToken)
    {
        var member = await repository.GetAsync(command.Id, cancellationToken);
        if (member is null)
        {
            return StaffErrors.NotFound(command.Id);
        }

        var result = member.Update(command.Input.Name ?? LocalizedText.Empty, command.Input.Email, languages.RequiredCodes);
        if (result.IsFailure)
        {
            return result.Error;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return member.ToDto();
    }
}

public sealed record SetStaffMemberActiveCommand(Guid Id, bool IsActive) : ICommand<StaffMemberDto>;

internal sealed class SetStaffMemberActiveHandler(IStaffRepository repository, IUnitOfWork unitOfWork) : ICommandHandler<SetStaffMemberActiveCommand, StaffMemberDto>
{
    public async Task<Result<StaffMemberDto>> Handle(SetStaffMemberActiveCommand command, CancellationToken cancellationToken)
    {
        var member = await repository.GetAsync(command.Id, cancellationToken);
        if (member is null)
        {
            return StaffErrors.NotFound(command.Id);
        }

        member.SetActive(command.IsActive);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return member.ToDto();
    }
}
