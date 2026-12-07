import { getCurrencyConfig, type L, type ServiceDocument } from '@/shared'

export const toCsv = (values: Array<string | number> | undefined) => (values ?? []).join(', ')

export const fromCsv = (text: string) =>
  text
    .split(/[,،]/)
    .map((s) => s.trim())
    .filter(Boolean)

export const fromCsvNumbers = (text: string) => fromCsv(text).map(Number).filter((n) => Number.isFinite(n))

/** Skeleton for a new service document; `emptyL` creates a value with every enabled language. */
export function newServiceDocument(emptyL: () => L): ServiceDocument {
  return {
    code: '',
    slug: '',
    name: emptyL(),
    summary: emptyL(),
    description: emptyL(),
    topic: '',
    audiences: ['individuals'],
    serviceType: 'procedural',
    fees: { summary: { type: 'none', currency: getCurrencyConfig().default }, groups: [], fines: [] },
    channels: ['website'],
    requirements: [],
    documentGroups: [],
    steps: [],
    faqs: [],
    application: {
      mode: 'internal',
      requiresLogin: true,
      form: { schema: { type: 'object', properties: {}, required: [] }, uiSchema: {} },
    },
  }
}
