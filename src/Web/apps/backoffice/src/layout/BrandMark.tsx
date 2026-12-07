import { useLocale } from '@/shared'
import logoAr from '@dsp/ui/assets/brand/moet-horizontal-ar.svg'
import logoArWhite from '@dsp/ui/assets/brand/moet-horizontal-ar-white.svg'
import logoEn from '@dsp/ui/assets/brand/moet-horizontal-en.svg'
import logoEnWhite from '@dsp/ui/assets/brand/moet-horizontal-en-white.svg'
import { cn } from '@/lib/utils'

/** Ministry logo for the current language (Arabic logo for Arabic, English otherwise); white variant in dark mode. Never mirrored. */
export function BrandMark({ className }: { className?: string }) {
  const { t, lang } = useLocale()
  const ar = lang === 'ar'
  return (
    <>
      <img src={ar ? logoAr : logoEn} alt={t('entity.logoAlt')} className={cn('w-auto dark:hidden', className)} />
      <img src={ar ? logoArWhite : logoEnWhite} alt={t('entity.logoAlt')} className={cn('hidden w-auto dark:block', className)} />
    </>
  )
}
