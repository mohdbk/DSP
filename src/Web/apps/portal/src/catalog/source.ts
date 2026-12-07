import { ApiError, catalogApi, fetchList, listLocally, listQuery, type ListQuery, type ListResult, type PublishedService, type ServiceSummary, type Topic } from '@dsp/shared'
import { config } from '../config'
// The mock catalogue (VITE_CATALOG_SOURCE=mock, no backend) is loaded only in mock mode, never in the API build path.
const mock = () => import('./mock').then((m) => m.mockCatalog)

// Mock latency; set localStorage 'dsp.mockDelay' (ms) to try loading states on a slow network.
const mockDelay = () => Number(window.localStorage.getItem('dsp.mockDelay')) || 120
const delay = <T,>(value: T) => new Promise<T>((resolve) => setTimeout(() => resolve(value), mockDelay()))

/** How the mock catalogue reads a field of a service for filters, facets and sorting (mock mode only). */
function serviceField(s: ServiceSummary, field: string): unknown {
  switch (field) {
    case 'topic':
      return s.topic.slug
    case 'audience':
      return s.audiences
    case 'isMostRequested':
      return s.isMostRequested ? 'true' : 'false'
    case 'popularity':
      return s.isMostRequested ? 1 : 0
    default:
      return (s as unknown as Record<string, unknown>)[field]
  }
}

/** Mock listing with the server's semantics (array fields such as audiences match any of their values). */
function listServicesLocally(rows: ServiceSummary[], query: ListQuery): ListResult<ServiceSummary> {
  const audiences = query.filters.audience
  const filtered = audiences?.length ? rows.filter((s) => s.audiences.some((a) => audiences.includes(a))) : rows
  const { audience: _a, ...filters } = query.filters
  const result = listLocally(filtered, { ...query, filters }, serviceField)
  if (query.facets.includes('audience')) {
    const counts = new Map<string, number>()
    for (const s of filtered) for (const a of s.audiences) counts.set(a, (counts.get(a) ?? 0) + 1)
    result.facets = { ...result.facets, audience: [...counts].map(([value, count]) => ({ value, count })) }
  }
  return result
}

/** Reads every page of a list (menus, the search palette and pickers need the whole, small set). */
async function allPages<T>(load: (query: ListQuery) => Promise<ListResult<T>>, base: Partial<ListQuery> = {}): Promise<T[]> {
  const items: T[] = []
  for (let page = 1; page < 50; page++) {
    const result = await load(listQuery({ ...base, page, pageSize: 100 }))
    items.push(...result.items)
    if (items.length >= result.totalCount || result.items.length === 0) break
  }
  return items
}

/**
 * Public catalogue access through the shared list contract (q, sort, page, pageSize, f.<field>, facets): the gateway
 * (default) or the local mock documents (VITE_CATALOG_SOURCE=mock).
 */
export const catalog = {
  listServices: (query: ListQuery, signal?: AbortSignal): Promise<ListResult<ServiceSummary>> =>
    config.catalogSource === 'mock' ? mock().then((m) => delay(listServicesLocally(m.services({}), query))) : fetchList<ServiceSummary>('/catalog/services', query, signal),
  listTopics: (query: ListQuery, signal?: AbortSignal): Promise<ListResult<Topic>> =>
    config.catalogSource === 'mock' ? mock().then((m) => delay(listLocally(m.topics(), query))) : fetchList<Topic>('/catalog/topics', query, signal),
  /** Every topic, in display order. */
  topics: (signal?: AbortSignal): Promise<Topic[]> => allPages((q) => catalog.listTopics(q, signal)).then((t) => [...t].sort((a, b) => a.order - b.order)),
  service: (idOrSlug: string, signal?: AbortSignal): Promise<PublishedService> => {
    if (config.catalogSource !== 'mock') return catalogApi.service(idOrSlug, signal)
    return mock().then((m) => {
      const found = m.service(idOrSlug)
      return found ? delay(found) : Promise.reject(new ApiError(404, { status: 404, title: 'Service not found' }))
    })
  },
}
