using Dsp.Contracts.Applications;
using Dsp.Contracts.Notifications;
using Dsp.Notifications.Application.Notifications;
using Dsp.Notifications.Domain.Notifications;
using Dsp.Platform.Application.Messaging;
using Dsp.Platform.Domain.Localization;

namespace Dsp.Notifications.Infrastructure.Messaging;

internal sealed class ApplicationSubmittedConsumer(
    ICommandHandler<DeliverNotificationCommand, Unit> handler, LanguageSettings languages, INotificationTemplateSource templates) : IIntegrationEventHandler<ApplicationSubmitted>
{
    public async Task HandleAsync(ApplicationSubmitted received, CancellationToken cancellationToken)
    {
        var m = received;
        var message = await StatusMessages.ForAsync("Submitted", m.ReferenceNumber, LocalizedText.From(m.ServiceName), null, languages, templates, cancellationToken);
        await handler.Handle(new DeliverNotificationCommand(
            $"submitted:{m.ApplicationId}", m.Applicant.UserId, m.Applicant.Email, null, message, m.ApplicationId, m.ReferenceNumber, "Submitted"), cancellationToken);
    }
}

internal sealed class ApplicationStatusChangedConsumer(
    ICommandHandler<DeliverNotificationCommand, Unit> handler, LanguageSettings languages, INotificationTemplateSource templates) : IIntegrationEventHandler<ApplicationStatusChanged>
{
    public async Task HandleAsync(ApplicationStatusChanged received, CancellationToken cancellationToken)
    {
        var m = received;
        if (m.NewStatus == "Submitted")
        {
            return; // resubmission: the citizen just did it themselves
        }

        var message = await StatusMessages.ForAsync(m.NewStatus, m.ReferenceNumber, LocalizedText.From(m.ServiceName), m.Note, languages, templates, cancellationToken,
            m.Reasons?.Select(r => LocalizedText.From(r.Label)).ToList(), m.Label is { } label ? LocalizedText.From(label.External) : null);
        await handler.Handle(new DeliverNotificationCommand(
            $"status:{m.ApplicationId}:{m.NewStatus}:{m.ChangedAt.UtcTicks}", m.Applicant.UserId, m.Applicant.Email, null, message, m.ApplicationId, m.ReferenceNumber, m.NewStatus),
            cancellationToken);
    }
}

/// <summary>Custom messages sent by workflow "Send notification" activities.</summary>
internal sealed class SendNotificationConsumer(ICommandHandler<DeliverNotificationCommand, Unit> handler) : IIntegrationEventHandler<SendNotification>
{
    public Task HandleAsync(SendNotification received, CancellationToken cancellationToken)
    {
        var m = received;
        return handler.Handle(new DeliverNotificationCommand(
            $"custom:{m.NotificationId}", m.RecipientUserId, m.RecipientEmail, m.RecipientMobile,
            new LocalizedMessage(LocalizedText.From(m.Title), LocalizedText.From(m.Body)), m.ApplicationId, m.ReferenceNumber, m.Type), cancellationToken);
    }
}
