import { useLocale } from '@dsp/shared'
import { useCountUp } from '@dsp/ui'

/**
 * Number that counts up to `value` (motion-safe; jumps to the value under reduced motion). The number exists once
 * in the text: the animated digits are hidden from assistive tech and from selection/copy; the final value is
 * the single readable (and copyable) copy.
 */
export function CountUp({ value }: { value: number }) {
  const { formatNumber } = useLocale()
  const shown = useCountUp(value)
  return (
    <>
      <span aria-hidden="true" className="select-none">{formatNumber(shown)}</span>
      <span className="sr-only">{formatNumber(value)}</span>
    </>
  )
}
