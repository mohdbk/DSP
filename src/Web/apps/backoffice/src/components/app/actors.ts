import { useLocale } from '@/shared'
import { useCallback } from 'react'

/**
 * Who did something, in words staff understand: the process engine ("workflow:<id>"), seeding and the system appear as
 * "System"; a citizen's sign-in id appears as their name when the page knows it. Anything else (staff sign-in names)
 * is shown as is.
 */
export function useActorLabel(known: Record<string, string | undefined> = {}) {
  const { t } = useLocale()
  return useCallback(
    (by: string | null | undefined) => {
      if (!by) return ''
      if (by.startsWith('workflow:') || by === 'system' || by === 'seed') return t('actors.system')
      return known[by] || by
    },
    // eslint-disable-next-line react-hooks/exhaustive-deps
    [t, JSON.stringify(known)],
  )
}
