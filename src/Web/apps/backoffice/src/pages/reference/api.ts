import { fetchAll, fetchList, type ListQuery } from '@/shared'
import { apiJson, type L } from '@/shared'

/* Reference module (lists of values used by forms, entity types and services). DTOs: src/Services/Reference/Dsp.Reference.Application/Lists/ListUseCases.cs. */

export interface ReferenceListSummary {
  code: string
  name: L
  description?: L | null
  parentListCode?: string | null
  itemCount: number
  version: number
}

export interface ReferenceItem {
  code: string
  labels: L
  order: number
  parentCode?: string | null
  isActive: boolean
  /** Codes of this value in other systems, by system name (e.g. { outsystems: "5c13c68a-…" }). */
  externalCodes: Record<string, string>
}

export interface ReferenceList {
  code: string
  name: L
  description?: L | null
  parentListCode?: string | null
  version: number
  items: ReferenceItem[]
  updatedAt: string
  updatedBy: string
}

export interface ReferenceListInput {
  name: L
  description?: L | null
  parentListCode?: string | null
}

export interface ReferenceItemInput {
  labels: L
  order: number
  parentCode?: string | null
  externalCodes: Record<string, string>
}

const base = '/reference/admin/lists'
const enc = encodeURIComponent

export const referenceAdminApi = {
  lists: (signal?: AbortSignal) => fetchAll<ReferenceListSummary>(base, signal, { sort: ['code'] }),
  listsPage: (query: ListQuery, signal?: AbortSignal) => fetchList<ReferenceListSummary>(base, query, signal),
  list: (code: string, signal?: AbortSignal) => apiJson<ReferenceList>(`${base}/${enc(code)}`, { signal }),
  saveList: (code: string, input: ReferenceListInput) => apiJson<ReferenceList>(`${base}/${enc(code)}`, { method: 'PUT', body: input }),
  saveItem: (code: string, item: string, input: ReferenceItemInput) =>
    apiJson<ReferenceList>(`${base}/${enc(code)}/items/${enc(item)}`, { method: 'PUT', body: input }),
  setItemActive: (code: string, item: string, active: boolean) =>
    apiJson<ReferenceList>(`${base}/${enc(code)}/items/${enc(item)}/active`, { method: 'POST', body: { active } }),
  map: (code: string, system: string, value: string) =>
    apiJson<ReferenceItem>(`${base}/${enc(code)}/map`, { query: { system, value } }),
}
