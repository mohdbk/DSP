import { useLocale } from '@dsp/shared'
import { useEffect, useState } from 'react'

/**
 * A citizen's own lists (applications, certificates…) change while they're away: reload when the tab comes back into
 * view, and say how fresh the data is ("Updated 2 minutes ago").
 */
export function useLiveList(reload: () => void, loading: boolean) {
  const { t, locale } = useLocale()
  const [loadedAt, setLoadedAt] = useState(() => Date.now())
  const [now, setNow] = useState(() => Date.now())

  useEffect(() => {
    if (!loading) setLoadedAt(Date.now())
  }, [loading])

  useEffect(() => {
    const onVisible = () => {
      if (document.visibilityState === 'visible' && Date.now() - loadedAt > 30_000) reload()
    }
    document.addEventListener('visibilitychange', onVisible)
    window.addEventListener('focus', onVisible)
    return () => {
      document.removeEventListener('visibilitychange', onVisible)
      window.removeEventListener('focus', onVisible)
    }
  }, [reload, loadedAt])

  useEffect(() => {
    const timer = window.setInterval(() => setNow(Date.now()), 30_000)
    return () => window.clearInterval(timer)
  }, [])

  const minutes = Math.max(0, Math.round((now - loadedAt) / 60_000))
  const ago = new Intl.RelativeTimeFormat(locale, { numeric: 'auto', numberingSystem: 'latn' } as Intl.RelativeTimeFormatOptions).format(-minutes, 'minute')
  return t('lists.updated', { ago })
}
