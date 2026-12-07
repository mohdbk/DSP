import { fetchAll } from '@/shared'
import { apiJson, type L } from '@/shared'

/* Notification types (docs/api-contract.md §6): database-managed; system types = application statuses + General. */

export type NotificationTone = 'Neutral' | 'Info' | 'Success' | 'Warning' | 'Danger'
export const NOTIFICATION_TONES: NotificationTone[] = ['Neutral', 'Info', 'Success', 'Warning', 'Danger']

export interface NotificationType {
  code: string
  name: L
  description?: L | null
  icon: string
  tone: NotificationTone
  emailEnabled: boolean
  smsEnabled: boolean
  isActive: boolean
  isSystem: boolean
  updatedAt?: string
  updatedBy?: string
}

export interface NotificationTypeInput {
  code?: string
  name: L
  description?: L | null
  icon: string
  tone: NotificationTone
  emailEnabled: boolean
  smsEnabled: boolean
  isActive?: boolean
}

const enc = encodeURIComponent
const base = '/notifications/admin/types'

export const notificationTypesApi = {
  list: (signal?: AbortSignal) => fetchAll<NotificationType>(base, signal, { sort: ['code'] }),
  icons: (signal?: AbortSignal) => apiJson<string[]>(`${base}/icons`, { signal }),
  create: (input: NotificationTypeInput) => apiJson<NotificationType>(base, { method: 'POST', body: input }),
  update: (code: string, input: NotificationTypeInput) => apiJson<NotificationType>(`${base}/${enc(code)}`, { method: 'PUT', body: input }),
  remove: (code: string) => apiJson<void>(`${base}/${enc(code)}`, { method: 'DELETE' }),
  activate: (code: string) => apiJson<void>(`${base}/${enc(code)}/activate`, { method: 'POST' }),
  deactivate: (code: string) => apiJson<void>(`${base}/${enc(code)}/deactivate`, { method: 'POST' }),
}
