using Dsp.Platform.Application.Abstractions;
using Dsp.Platform.Application.Messaging;
using Dsp.Platform.Domain;
using Dsp.Platform.Domain.Localization;
using Dsp.Registry.Application.Abstractions;
using Dsp.Registry.Domain.Items;

namespace Dsp.Registry.Application.Items;

/// <summary>
/// What the public verify page shows for a record: enough to tell whether it is genuine and in force, nothing more (no
/// data, no holder identifiers). <see cref="ParentNumber"/> names the record it belongs to (e.g. a branch's licence).
/// </summary>
public sealed record RecordVerificationDto(
    string Number, LocalizedText TypeName, LocalizedText HolderName, DateTimeOffset IssuedAt, DateTimeOffset? ExpiresAt,
    RegistryItemStatus Status, DateTimeOffset? StatusSince, string? ParentNumber);

/// <summary>Public: checks a record by the verification code its holder shared (anonymous, rate-limited at the gateway).</summary>
public sealed record VerifyRecordQuery(string Code) : IQuery<RecordVerificationDto>;

internal sealed class VerifyRecordHandler(IRegistryItemRepository items, IRegistryItemTypeRepository types, TimeProvider clock)
    : IQueryHandler<VerifyRecordQuery, RecordVerificationDto>
{
    private static readonly Error NotFound = Error.NotFound("Registry.RecordNotFound", "No record has this verification code.");

    public async Task<Result<RecordVerificationDto>> Handle(VerifyRecordQuery q, CancellationToken cancellationToken)
    {
        if (VerificationCodes.Normalize(q.Code) is not { } code || await items.FindByVerificationCodeAsync(code, cancellationToken) is not { } item)
        {
            return NotFound;
        }

        var now = clock.GetUtcNow();
        var type = await types.GetAsync(item.TypeCode, cancellationToken);
        var parent = item.ParentItemId is { } parentId ? await items.GetAsync(parentId, cancellationToken) : null;
        return new RecordVerificationDto(item.Number, type?.Name ?? LocalizedText.Of(("en", item.TypeCode)), item.Holder.Name, item.IssuedAt, item.ExpiresAt,
            item.EffectiveStatus(now), item.StatusSince(now), parent?.Number);
    }
}

/// <summary>Gives records issued before verification codes existed their code, in batches (idempotent; returns how many).</summary>
public sealed record BackfillVerificationCodesCommand : ICommand<int>;

internal sealed class BackfillVerificationCodesHandler(IRegistryItemRepository items, IUnitOfWork uow) : ICommandHandler<BackfillVerificationCodesCommand, int>
{
    public async Task<Result<int>> Handle(BackfillVerificationCodesCommand command, CancellationToken cancellationToken)
    {
        var total = 0;
        while (await items.ListWithoutVerificationCodeAsync(500, cancellationToken) is { Count: > 0 } batch)
        {
            total += batch.Count(i => i.EnsureVerificationCode());
            await uow.SaveChangesAsync(cancellationToken);
        }

        return total;
    }
}
