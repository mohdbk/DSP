import { fetchList, listQuery, type ApplicationSummary, type ListQuery, type ListResult } from '@dsp/shared'

const applicationField = (a: ApplicationSummary, field: string): unknown => (a as unknown as Record<string, unknown>)[field]

/** The citizen's applications on the shared list contract. */
export const listApplications = (q: ListQuery, signal?: AbortSignal): Promise<ListResult<ApplicationSummary>> =>
  fetchList<ApplicationSummary>('/applications/mine', q, signal, {}, applicationField)

/**
 * Applications that need the citizen now: a fee to pay or a correction requested. The list contract ANDs fields, so
 * these are two small queries, merged newest first.
 */
export async function listNeedsAction(signal: AbortSignal, pageSize = 10): Promise<{ items: ApplicationSummary[]; totalCount: number }> {
  const [pay, correct] = await Promise.all([
    listApplications(listQuery({ filters: { paymentStatus: ['Pending'] }, sort: ['-updatedAt'], pageSize }), signal),
    listApplications(listQuery({ filters: { status: ['ReturnedForCorrection'] }, sort: ['-updatedAt'], pageSize }), signal),
  ])
  const seen = new Set<string>()
  const items = [...pay.items, ...correct.items]
    .filter((a) => a.actionRequired && !seen.has(a.id) && (seen.add(a.id), true))
    .sort((a, b) => b.updatedAt.localeCompare(a.updatedAt))
    .slice(0, pageSize)
  return { items, totalCount: pay.totalCount + correct.totalCount }
}
