using Dsp.Contracts.Registry;
using Dsp.Platform.Application.Messaging;
using Dsp.Platform.Domain;
using Dsp.Registry.Application.Items;
using Dsp.Registry.Application.Entities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Dsp.Registry.Infrastructure.Messaging;

// Commands from service workflows. A failure throws, so the platform retries the message and then parks it in
// "registry-error" where it stays visible (a licence that should have been issued must never be silently dropped).

internal sealed class IssueRegistryItemHandler(ICommandHandler<IssueItemCommand, Guid> handler) : IIntegrationEventHandler<IssueRegistryItem>
{
    public async Task HandleAsync(IssueRegistryItem received, CancellationToken cancellationToken) =>
        (await handler.Handle(new IssueItemCommand(received), cancellationToken)).ThrowIfFailed("issue registry item");
}

internal sealed class RenewRegistryItemHandler(ICommandHandler<RenewItemCommand, Unit> handler) : IIntegrationEventHandler<RenewRegistryItem>
{
    public async Task HandleAsync(RenewRegistryItem received, CancellationToken cancellationToken) =>
        (await handler.Handle(new RenewItemCommand(received), cancellationToken)).ThrowIfFailed("renew registry item");
}

internal sealed class AmendRegistryItemHandler(ICommandHandler<AmendItemCommand, Unit> handler) : IIntegrationEventHandler<AmendRegistryItem>
{
    public async Task HandleAsync(AmendRegistryItem received, CancellationToken cancellationToken) =>
        (await handler.Handle(new AmendItemCommand(received), cancellationToken)).ThrowIfFailed("amend registry item");
}

internal sealed class ChangeRegistryItemStatusHandler(ICommandHandler<ChangeItemStatusFromWorkflowCommand, Unit> handler) : IIntegrationEventHandler<ChangeRegistryItemStatus>
{
    public async Task HandleAsync(ChangeRegistryItemStatus received, CancellationToken cancellationToken) =>
        (await handler.Handle(new ChangeItemStatusFromWorkflowCommand(received), cancellationToken)).ThrowIfFailed("change registry item status");
}

internal sealed class NotifyOrganizationRepresentativesHandler(ICommandHandler<NotifyRepresentativesCommand, int> handler)
    : IIntegrationEventHandler<NotifyOrganizationRepresentatives>
{
    public async Task HandleAsync(NotifyOrganizationRepresentatives received, CancellationToken cancellationToken) =>
        (await handler.Handle(new NotifyRepresentativesCommand(received), cancellationToken)).ThrowIfFailed("notify organisation representatives");
}

internal sealed class RegisterEntityFromApplicationHandler(ICommandHandler<RegisterEntityFromApplicationCommand, Guid> handler)
    : IIntegrationEventHandler<RegisterEntityFromApplication>
{
    public async Task HandleAsync(RegisterEntityFromApplication received, CancellationToken cancellationToken) =>
        (await handler.Handle(new RegisterEntityFromApplicationCommand(received), cancellationToken)).ThrowIfFailed("register the entity");
}

internal sealed class ChangeEntityRepresentativesHandler(ICommandHandler<ChangeEntityRepresentativesCommand, Unit> handler)
    : IIntegrationEventHandler<ChangeEntityRepresentatives>
{
    public async Task HandleAsync(ChangeEntityRepresentatives received, CancellationToken cancellationToken) =>
        (await handler.Handle(new ChangeEntityRepresentativesCommand(received), cancellationToken)).ThrowIfFailed("change the entity's representatives");
}

internal static class ResultExtensions
{
    public static void ThrowIfFailed(this Result result, string what)
    {
        if (result.IsFailure)
        {
            throw new InvalidOperationException($"Could not {what}: {result.Error.Code} {result.Error.Description}");
        }
    }
}

/// <summary>Hourly: marks items whose validity has passed as Expired and sends due expiry reminders (idempotent).</summary>
internal sealed class ItemExpiryService(IServiceScopeFactory scopes, ILogger<ItemExpiryService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromHours(1));
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                if (await scope.ServiceProvider.GetRequiredService<ICommandHandler<BackfillVerificationCodesCommand, int>>().Handle(new BackfillVerificationCodesCommand(), stoppingToken)
                    is { IsSuccess: true, Value: > 0 } coded)
                {
                    logger.LogInformation("Registry: gave {Count} record(s) a verification code", coded.Value);
                }

                var expired = await scope.ServiceProvider.GetRequiredService<ICommandHandler<ExpireDueItemsCommand, int>>().Handle(new ExpireDueItemsCommand(), stoppingToken);
                var reminded = await scope.ServiceProvider.GetRequiredService<ICommandHandler<SendExpiryRemindersCommand, int>>().Handle(new SendExpiryRemindersCommand(), stoppingToken);
                if ((expired.IsSuccess && expired.Value > 0) || (reminded.IsSuccess && reminded.Value > 0))
                {
                    logger.LogInformation("Registry: expired {Expired} item(s), sent {Reminders} expiry reminder(s)", expired.IsSuccess ? expired.Value : 0, reminded.IsSuccess ? reminded.Value : 0);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Registry expiry run failed");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
