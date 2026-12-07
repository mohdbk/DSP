import { useLocale } from '@dsp/shared'
import { useLocation } from 'react-router'

/**
 * Shown on paper only: who published the page, its address and when it was printed, in place of the site header
 * (hidden in print).
 */
export function PrintHeader() {
  const { t, formatDateTime } = useLocale()
  useLocation() // re-render on navigation
  // The real address, with its language (the router's path has none).
  const address = `${window.location.origin}${window.location.pathname}`
  return (
    <div className="dsp-print-header hidden print:flex">
      <div>
        <p className="font-bold">{t('app.ministry')}</p>
        <p>{t('app.siteName')}</p>
      </div>
      <div className="text-end">
        <p dir="ltr">{address}</p>
        <p>{t('print.printedAt', { time: formatDateTime(new Date().toISOString()) })}</p>
      </div>
    </div>
  )
}
