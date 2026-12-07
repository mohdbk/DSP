import { fetchList, listQuery, type L, type ListResult, type NotificationItem } from '@dsp/shared'
import { notificationIcon, type Tone } from '@dsp/ui'
import { useEffect, useState } from 'react'

export type NotificationTone = 'Neutral' | 'Info' | 'Success' | 'Warning' | 'Danger'

/** A notification type as managed in the back office (GET /api/notifications/types). */
export interface NotificationType {
  code: string
  name: L
  description?: L
  icon: string
  tone: NotificationTone
  isActive: boolean
}

/** Notification tone → the shared icon tile's tone. */
export const toneOf: Record<NotificationTone, Tone> = {
  Neutral: 'neutral',
  Info: 'info',
  Success: 'success',
  Warning: 'warning',
  Danger: 'danger',
}

/** Used only until the types endpoint answers (same codes, icons and tones as the system types). */
const FALLBACK: NotificationType[] = [
  { code: 'Submitted', icon: 'paper-plane', tone: 'Info' },
  { code: 'PendingPayment', icon: 'credit-card', tone: 'Warning' },
  { code: 'UnderReview', icon: 'magnifying-glass', tone: 'Info' },
  { code: 'ReturnedForCorrection', icon: 'pencil', tone: 'Warning' },
  { code: 'Approved', icon: 'check-circle', tone: 'Success' },
  { code: 'Rejected', icon: 'x-circle', tone: 'Danger' },
  { code: 'Cancelled', icon: 'prohibit', tone: 'Neutral' },
  { code: 'General', icon: 'bell', tone: 'Neutral' },
].map((t) => ({ ...t, name: {}, isActive: true }) as NotificationType)

const REFRESH_MS = 60_000
let cache: { at: number; types: NotificationType[] } | undefined
let inflight: Promise<NotificationType[] | undefined> | undefined
const listeners = new Set<(types: NotificationType[]) => void>()

function refresh(force = false) {
  if (!force && cache && Date.now() - cache.at < REFRESH_MS) return
  // A list endpoint like every other: read all pages (there are only a handful of types).
  inflight ??= fetchList<NotificationType>('/notifications/types', listQuery({ pageSize: 100 })).then((r) => r.items)
    .then((types) => {
      cache = { at: Date.now(), types }
      listeners.forEach((l) => l(types))
      return types
    })
    .catch(() => undefined) // endpoint not live yet: keep the fallback
    .finally(() => {
      inflight = undefined
    })
}

/** Notification types, cached for the session and refreshed every minute and when the window regains focus. */
export function useNotificationTypes(): NotificationType[] {
  const [types, setTypes] = useState<NotificationType[]>(() => cache?.types ?? FALLBACK)
  useEffect(() => {
    listeners.add(setTypes)
    refresh()
    const id = window.setInterval(() => refresh(true), REFRESH_MS)
    const onFocus = () => refresh()
    window.addEventListener('focus', onFocus)
    return () => {
      listeners.delete(setTypes)
      window.clearInterval(id)
      window.removeEventListener('focus', onFocus)
    }
  }, [])
  return types
}

export interface NotificationLook {
  Icon: ReturnType<typeof notificationIcon>
  tone: Tone
  type?: NotificationType
}

/** Icon, tone and type for a notification; unknown or legacy ("Custom") types use the generic bell. */
export function lookFor(n: NotificationItem, types: NotificationType[]): NotificationLook {
  const type = types.find((t) => t.code === n.type) ?? types.find((t) => t.code === 'General')
  return { Icon: notificationIcon(type?.icon), tone: toneOf[type?.tone ?? 'Neutral'] ?? 'neutral', type: type?.code === n.type ? type : undefined }
}

/** "5 minutes ago" / "قبل 5 دقائق" (Intl.RelativeTimeFormat). */
export function relativeTime(iso: string, locale: string, now = Date.now()): string {
  const diff = (new Date(iso).getTime() - now) / 1000
  const rtf = new Intl.RelativeTimeFormat(`${locale}-u-nu-latn`, { numeric: 'auto', style: 'long' }) // Latin digits in every language
  const abs = Math.abs(diff)
  if (abs < 60) return rtf.format(Math.round(diff), 'second')
  if (abs < 3600) return rtf.format(Math.round(diff / 60), 'minute')
  if (abs < 86400) return rtf.format(Math.round(diff / 3600), 'hour')
  if (abs < 86400 * 7) return rtf.format(Math.round(diff / 86400), 'day')
  return rtf.format(Math.round(diff / (86400 * 7)), 'week')
}

export type DayGroup = 'today' | 'week' | 'earlier'
export function dayGroup(iso: string, now = new Date()): DayGroup {
  const d = new Date(iso)
  const startToday = new Date(now.getFullYear(), now.getMonth(), now.getDate()).getTime()
  if (d.getTime() >= startToday) return 'today'
  if (d.getTime() >= startToday - 6 * 86400000) return 'week'
  return 'earlier'
}

// ---- the citizen's notifications on the shared list contract ----
const notificationField = (n: NotificationItem, field: string): unknown => (field === 'read' ? (n.readAt ? 'true' : 'false') : (n as unknown as Record<string, unknown>)[field])

export type NotificationList = ListResult<NotificationItem> & { unreadCount?: number }

/** The citizen's notifications on the shared list contract (unread count from the "read" facet). */
export const listNotifications = (q: Parameters<typeof fetchList>[1], signal?: AbortSignal) =>
  fetchList<NotificationItem>('/notifications/mine', q, signal, {}, notificationField) as Promise<NotificationList>

export const unreadOf = (data: NotificationList | undefined) => data?.facets?.read?.find((f) => f.value === 'false')?.count ?? data?.unreadCount ?? 0
