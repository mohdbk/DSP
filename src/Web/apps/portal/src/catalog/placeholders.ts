import type { ServiceSummary, Topic } from '@dsp/shared'

/*
 * Generated placeholder data for first visits (before any response has been remembered by usePlaceholders).
 * Typical lengths of real catalogue text, so AutoSkeleton draws realistic line boxes. Never shown as text.
 */

const names = ['Register a trademark', 'Registration of private joint stock company', 'Enquire about a commercial agency', 'Registering a patent', 'Resolve consumer complaints', 'Foreign entity branch amendment']
const summary = 'A short description of what this service does and who it is for, two lines long.'

const l = (text: string) => ({ en: text, ar: text })

export function placeholderServices(count = 8): ServiceSummary[] {
  return Array.from({ length: count }, (_, i) => ({
    id: `placeholder-${i}`,
    code: `PLACEHOLDER-${i}`,
    slug: `placeholder-${i}`,
    version: 1,
    name: l(names[i % names.length]),
    summary: l(summary),
    topic: { slug: 'placeholder', name: l('Topic name') },
    audiences: ['individuals', 'businesses', 'government'],
    feeSummary: { type: 'fixed', amount: 750, currency: 'AED' },
    processingTime: { value: 5, unit: 'workingDays' },
    channels: [],
    isMostRequested: i < 5,
    icon: 'business',
    applicationMode: 'external',
    updatedAt: '2026-01-01T00:00:00Z',
  }))
}

export function placeholderTopics(count = 8): Topic[] {
  return Array.from({ length: count }, (_, i) => ({ slug: `placeholder-${i}`, name: l(i % 2 ? 'Commercial agencies' : 'Consumer protection'), icon: 'business', order: i, serviceCount: 9 }))
}
