import { createContext, useContext } from 'react'
import type { AccessMe } from '@/shared'

export interface AccessValue {
  me: AccessMe
  has: (permission: string) => boolean
  hasAny: (...permissions: string[]) => boolean
}

export const AccessContext = createContext<AccessValue | null>(null)

export function useAccess(): AccessValue {
  const value = useContext(AccessContext)
  if (!value) throw new Error('useAccess must be used inside <AccessProvider>')
  return value
}

/** GET /api/access/me returns `name` as a localised map (L); older tokens give a plain string. */
export function meName(me: AccessMe, l: (v: Record<string, string>) => string): string {
  const n = me.name as unknown
  return typeof n === 'string' ? n : n && typeof n === 'object' ? l(n as Record<string, string>) : ''
}
