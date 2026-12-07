import { AegovButton, AegovDropdown } from '@aegov/designsystem-react'
import { CheckIcon, ChevronDownIcon, GlobeIcon, cn } from '@dsp/ui'
import { useLocale } from '../i18n/useLocale'
import { appPath, isPathLanguageEnabled, localePath } from '../routing/pathLanguage'

/**
 * Language switcher built from the database-managed language list.
 * - `topbar`: the official top bar's plain link (AEGOV header pattern): with two languages it names the other
 *   language in its own script and switches on click; the label hides below lg, leaving the globe.
 * - default: a "Language" button that opens an AEGOV dropdown with every language, the current one ticked.
 */
export function LanguageSwitch({ className, variant = 'menu' }: { className?: string; variant?: 'menu' | 'topbar' }) {
  const { t, lang, languages, setLanguage } = useLocale()
  if (languages.length < 2) return null
  const others = languages.filter((x) => x.code !== lang)

  if (variant === 'topbar' && others.length === 1) {
    const other = others[0]
    return (
      <a
        href={typeof window === 'undefined' ? '#' : isPathLanguageEnabled() ? localePath(appPath() + window.location.search, other.code) : window.location.pathname + window.location.search}
        hrefLang={other.code}
        lang={other.code}
        className={cn('inline-flex h-5 items-center gap-2 text-sm! text-aeblack-100! focus-visible:text-aeblack-800! no-underline', className)}
        onClick={(e) => {
          e.preventDefault()
          setLanguage(other.code)
        }}
      >
        <GlobeIcon aria-hidden="true" className="size-4" />
        <span dir={other.dir} className={cn('hidden lg:inline', other.dir === 'rtl' && 'font-notokufi')}>
          {other.nativeName}
        </span>
        <span className="sr-only">{t('lang.switchHint', { name: other.englishName })}</span>
      </a>
    )
  }

  return (
    <AegovDropdown align="end">
      <AegovButton appearance="link" variant="neutral-max" size="sm" className={className} aria-label={`${t('lang.label')}: ${languages.find((x) => x.code === lang)?.nativeName ?? lang}`}>
        <GlobeIcon aria-hidden="true" className="size-5 text-primary-700" />
        <span>{t('lang.label')}</span>
        <ChevronDownIcon aria-hidden="true" className="size-4 text-aeblack-500" />
      </AegovButton>
      <div slot="dropdown-content" className="flex w-56 flex-col gap-0.5 p-1.5" role="group" aria-label={t('lang.label')}>
        {languages.map((x) => {
          const active = x.code === lang
          return (
            <AegovButton
              key={x.code}
              className="menu-row"
              appearance="link"
              variant="neutral-max"
              size="sm"
              isFull
              isBold={false}
              aria-current={active ? 'true' : undefined}
              onAegovButtonClick={() => !active && setLanguage(x.code)}
            >
              <span className="flex min-w-0 flex-1 flex-col items-start text-start">
                <span lang={x.code} dir={x.dir} className={active ? 'font-semibold text-primary-800' : 'text-aeblack-800'}>
                  {x.nativeName}
                </span>
                {x.englishName !== x.nativeName && <span className="text-xs text-aeblack-500">{x.englishName}</span>}
              </span>
              {active && <CheckIcon aria-hidden="true" className="size-4 text-primary-700" weight="bold" />}
            </AegovButton>
          )
        })}
      </div>
    </AegovDropdown>
  )
}
