import { AegovLink } from '@aegov/designsystem-react'
import { useLocale, localePath } from '@dsp/shared'
import { ChevronEndIcon } from '@dsp/ui'
import { useServiceQuery, useTopics } from '../catalog/hooks'
import { onListArrowKeys } from './NotificationsBell'
import { TopicIcon } from './TopicIcon'

/**
 * Services mega menu (navbar dropdown content), laid out like the UAE Design System site's menu: the aegov-dropdown
 * draws the panel; topics on the left (icon tile, name, service count), most requested services and the catalogue
 * link in the tinted side column. Links are aegov-link; arrow keys move between them.
 */
export function ServicesMegaMenu() {
  const { t, l } = useLocale()
  const topics = useTopics()
  const services = useServiceQuery({ filters: { isMostRequested: ['true'] }, sort: ['name'], pageSize: 5 })
  // Until editors mark services as most requested, show the most used ones (as the home page does).
  const noneMarked = services.data !== undefined && services.data.items.length === 0
  const mostUsed = useServiceQuery({ sort: ['-popularity', 'name'], pageSize: 5 }, noneMarked)
  const popular = (noneMarked ? mostUsed.data?.items : services.data?.items) ?? []
  return (
    <div className="grid w-mega max-h-mega grid-cols-1 overflow-y-auto overscroll-contain motion-safe:animate-drop-in lg:grid-cols-5">
      <section aria-labelledby="mega-topics" className="px-3 py-5 lg:col-span-3" onKeyDown={onListArrowKeys}>
        <p id="mega-topics" className="mb-3 px-2 text-lg font-bold text-aeblack-900">
          {t('nav.topics')}
        </p>
        <ul className="grid grid-cols-1 gap-1 sm:grid-cols-2">
          {(topics.data ?? []).map((topic) => (
            <li key={topic.slug} data-row>
              <AegovLink href={localePath(`/services?f.topic=${encodeURIComponent(topic.slug)}`)} isBold={false} extraClass="group flex! items-start gap-3 rounded-xl p-2 no-underline!">
                <span aria-hidden="true" className="grid size-10 shrink-0 place-items-center rounded-lg bg-primary-50">
                  <TopicIcon icon={topic.icon} className="size-6 text-primary-700 group-hover:text-primary-500" />
                </span>
                <span className="min-w-0">
                  <span className="block font-medium text-aeblack-800 group-hover:text-primary-800">{l(topic.name)}</span>
                  <span className="block text-sm text-aeblack-500 group-hover:text-primary-500">{t('nav.servicesCount', { count: topic.serviceCount })}</span>
                </span>
              </AegovLink>
            </li>
          ))}
        </ul>
      </section>
      <section aria-labelledby="mega-popular" className="bg-aeblack-50 px-6 py-7 lg:col-span-2" onKeyDown={onListArrowKeys}>
        <p id="mega-popular" className="text-lg font-bold text-aeblack-900">
          {t('nav.mostRequested')}
        </p>
        <ul className="mt-4 mb-6 space-y-2">
          {popular.map((s) => (
            <li key={s.id} data-row className="flex items-center gap-3">
              <ChevronEndIcon aria-hidden="true" className="size-3 shrink-0 text-primary-600" />
              <AegovLink href={localePath(`/services/${s.slug}`)}>{l(s.name)}</AegovLink>
            </li>
          ))}
          <li data-row className="flex items-center gap-3">
            <ChevronEndIcon aria-hidden="true" className="size-3 shrink-0 text-primary-600" />
            <AegovLink href={localePath('/services')}>{t('nav.allServices')}</AegovLink>
          </li>
        </ul>
      </section>
    </div>
  )
}
