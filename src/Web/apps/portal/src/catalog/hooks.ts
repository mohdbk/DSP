import { listQuery, useAsync, type ListQuery, type ListResult, type ServiceSummary, type Topic } from '@dsp/shared'
import { catalog } from './source'

let topicsCache: Promise<Topic[]> | undefined

/** Topics (cached for the session; used by the mega menu, chips and breadcrumbs). */
export function useTopics() {
  return useAsync(() => (topicsCache ??= catalog.topics().catch((e: unknown) => {
    topicsCache = undefined
    throw e
  })), 'topics')
}

/**
 * One server-side query of the catalogue (search, filters, sort and size decided by the server's list contract): every
 * catalogue section asks for exactly what it shows instead of downloading the catalogue. Disabled queries resolve empty.
 */
export function useServiceQuery(query: Partial<ListQuery>, enabled = true) {
  const key = JSON.stringify(query)
  return useAsync<ListResult<ServiceSummary> | undefined>(
    (signal) => (enabled ? catalog.listServices(listQuery(query), signal) : Promise.resolve(undefined)),
    `services:${key}:${enabled}`,
  )
}

/** One server-side query of the topics (e.g. the search palette's matching topics). */
export function useTopicQuery(query: Partial<ListQuery>, enabled = true) {
  const key = JSON.stringify(query)
  return useAsync<ListResult<Topic> | undefined>((signal) => (enabled ? catalog.listTopics(listQuery(query), signal) : Promise.resolve(undefined)), `topics:${key}:${enabled}`)
}
