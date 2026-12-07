using Dsp.Catalog.Application.Abstractions;
using Dsp.Catalog.Application.Services;
using Dsp.Catalog.Domain.Topics;
using Dsp.Platform.Application.Abstractions;
using Dsp.Platform.Application.Messaging;
using Dsp.Platform.Domain;
using Dsp.Platform.Domain.Localization;

namespace Dsp.Catalog.Application.Topics;

public sealed record UpsertTopicCommand(string Slug, LocalizedText Name, string? Icon, int Order) : ICommand<TopicDto>;

internal sealed class UpsertTopicHandler(ITopicRepository topics, IUnitOfWork uow, LanguageSettings languages) : ICommandHandler<UpsertTopicCommand, TopicDto>
{
    public async Task<Result<TopicDto>> Handle(UpsertTopicCommand c, CancellationToken cancellationToken)
    {
        var name = c.Name;
        var required = languages.RequiredCodes;
        var topic = await topics.GetAsync(c.Slug.Trim().ToLowerInvariant(), cancellationToken);
        if (topic is null)
        {
            var created = Topic.Create(c.Slug, name, c.Icon, c.Order, required);
            if (created.IsFailure)
            {
                return created.Error;
            }

            topic = created.Value;
            topics.Add(topic);
        }
        else if (topic.Update(name, c.Icon, c.Order, required) is { IsFailure: true } failed)
        {
            return failed.Error;
        }

        await uow.SaveChangesAsync(cancellationToken);
        return new TopicDto(topic.Slug, topic.Name, topic.Icon, topic.Order, 0);
    }
}
