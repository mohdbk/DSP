import { AegovBadge } from '@aegov/designsystem-react'
import { useLocale, type ServiceSummary, localePath } from '@dsp/shared'
import { ClockIcon, CoinsIcon, LinkCard, SparkleIcon } from '@dsp/ui'
import { useServiceFormat } from '../catalog/format'
import { topicIcon } from './TopicIcon'

/** Meta row: topic, processing time and fee, each with its icon (never colour alone). */
function Meta({ service, topic }: { service: ServiceSummary; topic?: boolean }) {
  const { l } = useLocale()
  const { fee, time } = useServiceFormat()
  const tm = time(service.processingTime)
  return (
    <span className="flex flex-wrap items-center gap-x-4 gap-y-1.5 text-sm text-aeblack-500">
      {topic && <span>{l(service.topic.name)}</span>}
      {tm && (
        <span className="inline-flex min-w-0 max-w-full items-center gap-1.5">
          <ClockIcon aria-hidden="true" className="size-4 shrink-0" />
          <span className="truncate">{tm}</span>
        </span>
      )}
      <span className="inline-flex items-center gap-1.5 font-medium text-aeblack-800">
        <CoinsIcon aria-hidden="true" className="size-4 text-aeblack-500" />
        {fee(service.feeSummary)}
      </span>
    </span>
  )
}

/**
 * Service tile on the shared `LinkCard`: icon chip, title, summary, meta footer (topic, time, fee).
 * `featured` is the larger tile with the "most requested" badge.
 */
export function ServiceCard({ service, featured }: { service: ServiceSummary; featured?: boolean }) {
  const { l, t } = useLocale()
  const href = localePath(`/services/${service.slug}`)

  if (featured) {
    return (
      <LinkCard
        href={href}
        icon={topicIcon(service.icon)}
        badge={
          <AegovBadge variant="aegold" size="sm">
            <span className="inline-flex items-center gap-1">
              <SparkleIcon aria-hidden="true" className="size-3.5" />
              {t('home.mostRequested')}
            </span>
          </AegovBadge>
        }
        title={<span className="text-xl sm:text-2xl">{l(service.name)}</span>}
        meta={<Meta service={service} topic />}
      >
        <p className="line-clamp-3 text-lg">{l(service.summary)}</p>
      </LinkCard>
    )
  }

  return (
    <LinkCard href={href} icon={topicIcon(service.icon)} title={l(service.name)} meta={<Meta service={service} topic />}>
      <p className="line-clamp-2">{l(service.summary)}</p>
    </LinkCard>
  )
}

/** Compact row: icon chip, title, topic · time · fee, arrow. */
export function ServiceRow({ service }: { service: ServiceSummary }) {
  const { l } = useLocale()
  return <LinkCard href={localePath(`/services/${service.slug}`)} size="sm" icon={topicIcon(service.icon)} title={l(service.name)} meta={<Meta service={service} topic />} />
}
