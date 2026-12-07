import { useLocale, type FeeSummary, type ProcessingTime } from '@dsp/shared'
import { useCallback } from 'react'

/** Display helpers for service attributes (fees, processing time, channels). */
export function useServiceFormat() {
  const { t, formatMoney } = useLocale()

  const fee = useCallback(
    (summary: FeeSummary | undefined) => {
      if (!summary || summary.type === 'none' || !summary.amount) return t('card.noFee')
      const amount = formatMoney(summary.amount, summary.currency || 'AED')
      return summary.type === 'from' ? t('card.fromFee', { amount }) : amount
    },
    [t, formatMoney],
  )

  const time = useCallback(
    (pt: ProcessingTime | undefined) => {
      if (!pt) return ''
      if (pt.unit === 'instant') return t('time.instant')
      // Cards and tiles show the short form only; prose notes live on the service page.
      if (pt.value === undefined) return pt.note ? t('time.seeDetails') : ''
      return t(`time.${pt.unit}`, { count: pt.value, defaultValue: `${pt.value} ${pt.unit}` })
    },
    [t],
  )

  const channel = useCallback((c: string) => t(`channel.${c}`, { defaultValue: c }), [t])

  return { fee, time, channel }
}
