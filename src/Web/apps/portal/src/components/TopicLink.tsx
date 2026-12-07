import { useLocale, type Topic, localePath } from '@dsp/shared'
import { LinkCard } from '@dsp/ui'
import { CountUp } from './Motion'
import { topicIcon } from './TopicIcon'

/** "Browse by topic" tile: icon chip, topic name, service count, arrow. Links to the catalogue filtered by the topic. */
export function TopicLink({ topic }: { topic: Topic }) {
  const { t, l } = useLocale()
  const count = `${topic.serviceCount} ${t('home.servicesWord', { count: topic.serviceCount })}`
  return (
    <LinkCard
      href={localePath(`/services?f.topic=${encodeURIComponent(topic.slug)}`)}
      size="sm"
      icon={topicIcon(topic.icon)}
      title={
        <>
          {l(topic.name)}
          {/* The count is part of the link's name: "Commercial agencies, 1 service". */}
          <span className="sr-only">, {count}</span>
        </>
      }
    >
      <span aria-hidden="true" className="text-sm text-aeblack-500">
        <CountUp value={topic.serviceCount} /> {t('home.servicesWord', { count: topic.serviceCount })}
      </span>
    </LinkCard>
  )
}
