import { fetchList, listQuery, type DocumentInfo, type EntitySummary, type EntityType, type ListQuery, type ListResult, type RegistryItemSummary } from '@dsp/shared'

/*
 * The citizen's own lists on the shared server-side list contract. Full list pages use them through useServerList;
 * pickers (e.g. "Applying as") read every page with `all…`.
 */

const recordField = (r: RegistryItemSummary, field: string): unknown =>
  field === 'type' ? r.typeCode : field === 'holder' ? (r.holder.kind === 'Person' ? 'me' : r.holder.id) : (r as unknown as Record<string, unknown>)[field]

const entityField = (e: EntitySummary, field: string): unknown =>
  field === 'type' ? e.typeCode : field === 'name' ? e.name : (e as unknown as Record<string, unknown>)[field]

export const accountLists = {
  entities: (q: ListQuery, signal?: AbortSignal): Promise<ListResult<EntitySummary>> => fetchList<EntitySummary>('/registry/me/entities', q, signal, {}, entityField),
  records: (q: ListQuery, signal?: AbortSignal): Promise<ListResult<RegistryItemSummary>> => fetchList<RegistryItemSummary>('/registry/me/items', q, signal, {}, recordField),
}

async function every<T>(load: (q: ListQuery) => Promise<ListResult<T>>, base: Partial<ListQuery> = {}): Promise<T[]> {
  const out: T[] = []
  for (let page = 1; page < 50; page++) {
    const r = await load(listQuery({ ...base, page, pageSize: 100 }))
    out.push(...r.items)
    if (out.length >= r.totalCount || r.items.length === 0) break
  }
  return out
}

/** Every entity the citizen represents (pickers). */
export const allEntities = (signal?: AbortSignal) => every((q) => accountLists.entities(q, signal), { sort: ['name'] })

/** Every record the citizen or their entities hold (pickers). */
export const allRecords = (signal?: AbortSignal) => every((q) => accountLists.records(q, signal), { sort: ['-issuedAt'] })

/** Entity types the citizen can register (small list: every page). */
export const allEntityTypes = (signal?: AbortSignal) =>
  every((q) => fetchList<EntityType>('/registry/me/entity-types', q, signal), { sort: ['name'] })

/** Every document attached to an application, oldest first. */
export const allApplicationDocuments = (applicationId: string, signal?: AbortSignal) =>
  every((q) => fetchList<DocumentInfo>(`/documents/by-application/${encodeURIComponent(applicationId)}`, q, signal), { sort: ['uploadedAt'] })
