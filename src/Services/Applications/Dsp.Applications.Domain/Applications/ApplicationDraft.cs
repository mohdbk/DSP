using Dsp.Platform.Domain;
using Dsp.Platform.Domain.Localization;

namespace Dsp.Applications.Domain.Applications;

/// <summary>
/// An application being filled in: the citizen's form data for one service, saved as they type so an interruption loses
/// nothing. One draft per citizen and service; it is deleted when the application is submitted.
/// </summary>
public sealed class ApplicationDraft : AggregateRoot<Guid>
{
    public const int MaxDataLength = 512_000;

    private ApplicationDraft() { } // EF Core

    public string UserId { get; private set; } = null!;
    public Guid ServiceId { get; private set; }
    public LocalizedText ServiceName { get; private set; } = LocalizedText.Empty;
    public string Data { get; private set; } = "{}";
    public Guid? OnBehalfOfEntityId { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    public static Result<ApplicationDraft> Create(string userId, Guid serviceId, LocalizedText serviceName, string data, Guid? onBehalfOf, DateTimeOffset now)
    {
        var draft = new ApplicationDraft { Id = Guid.CreateVersion7(), UserId = userId, ServiceId = serviceId, CreatedAt = now };
        var updated = draft.Update(serviceName, data, onBehalfOf, now);
        return updated.IsFailure ? updated.Error : draft;
    }

    public Result Update(LocalizedText serviceName, string data, Guid? onBehalfOf, DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(data) || data.Length > MaxDataLength)
        {
            return Error.Validation("Drafts.Invalid", "The draft is empty or too large.", new Dictionary<string, string[]> { ["data"] = ["The draft is empty or too large."] });
        }

        (ServiceName, Data, OnBehalfOfEntityId, UpdatedAt) = (serviceName, data, onBehalfOf, now);
        return Result.Success();
    }
}
