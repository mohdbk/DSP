import type { PublishedService, ServiceDocument, ServiceSummary, Topic } from '@dsp/shared'
import seedTopics from './seed/topics.json'

/**
 * Local catalogue used when VITE_CATALOG_SOURCE=mock (no backend). Shapes follow docs/api-contract.md §1.
 * The documents are a curated copy of the Ministry of Economy and Tourism seed catalogue
 * (src/Services/Catalog/.../Seed/moet), one or two services per main topic, so mock mode looks like the real portal.
 * Refresh the copy from the seed when the seed changes.
 */

const topics = seedTopics as Omit<Topic, 'serviceCount'>[]

const documents: ServiceDocument[] = Object.values(import.meta.glob<{ default: ServiceDocument }>('./seed/services/*.json', { eager: true }))
  .map((m) => m.default)
  .sort((a, b) => Number(!!b.isMostRequested) - Number(!!a.isMostRequested) || a.name.en.localeCompare(b.name.en))

const published: PublishedService[] = documents.map((document, i) => ({
  id: `mock-${i + 1}`,
  version: 1,
  publishedAt: '2026-10-06T08:00:00Z',
  isActive: true,
  document,
}))

function toSummary(p: PublishedService): ServiceSummary {
  const d = p.document
  const topic = topics.find((t) => t.slug === d.topic)
  return {
    id: p.id,
    code: d.code,
    slug: d.slug,
    version: p.version,
    name: d.name,
    summary: d.summary,
    topic: { slug: d.topic, name: topic?.name ?? { en: d.topic, ar: d.topic } },
    audiences: d.audiences,
    feeSummary: d.fees.summary,
    processingTime: d.processingTime,
    channels: d.channels ?? [],
    isMostRequested: !!d.isMostRequested,
    icon: d.icon,
    applicationMode: d.application.mode,
    updatedAt: p.publishedAt,
  }
}

const norm = (s: string) => s.toLowerCase().replace(/[أإآ]/g, 'ا').replace(/ة/g, 'ه').replace(/ى/g, 'ي')

export const mockCatalog = {
  topics(): Topic[] {
    return topics.map((t) => ({ ...t, serviceCount: documents.filter((d) => d.topic === t.slug).length }))
  },
  services(filter: { topic?: string; audience?: string; q?: string }): ServiceSummary[] {
    const q = filter.q ? norm(filter.q.trim()) : ''
    return published
      .filter((p) => !filter.topic || p.document.topic === filter.topic)
      .filter((p) => !filter.audience || p.document.audiences.includes(filter.audience as never))
      .filter((p) => !q || norm(JSON.stringify([p.document.name, p.document.summary, p.document.description, p.document.searchKeywords])).includes(q))
      .map(toSummary)
  },
  service(idOrSlug: string): PublishedService | undefined {
    return published.find((p) => p.id === idOrSlug || p.document.slug === idOrSlug)
  },
}
