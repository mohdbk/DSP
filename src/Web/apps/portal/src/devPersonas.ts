import type { DevPersona } from '@dsp/shared'

export const DEV_TOKEN_KEY = 'dsp.portal.devToken'

/** Test citizens for development sign-in (VITE_AUTH_MODE=dev). */
export const portalPersonas: DevPersona[] = [
  {
    id: 'citizen-001',
    label: { en: 'Sara Ahmed', ar: 'سارة أحمد' },
    description: { en: 'Citizen with Emirates ID 784-1990-1234567-1', ar: 'مواطنة برقم هوية 784-1990-1234567-1' },
    body: { kind: 'citizen', sub: 'citizen-001', name: 'Sara Ahmed', nameAr: 'سارة أحمد', email: 'sara@example.ae', emiratesId: '784-1990-1234567-1' },
  },
  {
    id: 'citizen-002',
    label: { en: 'Omar Khalid', ar: 'عمر خالد' },
    description: { en: 'Citizen without an Emirates ID claim', ar: 'متعامل بدون رقم هوية' },
    body: { kind: 'citizen', sub: 'citizen-002', name: 'Omar Khalid', nameAr: 'عمر خالد', email: 'omar@example.ae' },
  },
]
