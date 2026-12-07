import type { DocumentGroup, ServiceDocumentItem } from '@dsp/shared'

export const MAX_DOCUMENT_SIZE = 10 * 1024 * 1024
export const DOCUMENT_TYPES = ['.pdf', '.jpg', '.jpeg', '.png']

export type PickedDocuments = Record<string, File | null>

/** Distinct documents across all groups (by code). */
export function allDocuments(groups: DocumentGroup[] | undefined): ServiceDocumentItem[] {
  const seen = new Map<string, ServiceDocumentItem>()
  for (const g of groups ?? []) for (const d of g.documents) if (!seen.has(d.code)) seen.set(d.code, d)
  return [...seen.values()]
}
