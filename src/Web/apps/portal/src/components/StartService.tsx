import { AegovLink } from '@aegov/designsystem-react'
import { useLocale, type ServiceDocument, localePath } from '@dsp/shared'
import { ArrowEndIcon, ArrowUpEndIcon } from '@dsp/ui'

/** Where an external service continues: its configured platform name, else the address's domain. */
export function usePlatformName() {
  const { l } = useLocale()
  return (doc: ServiceDocument): string => {
    if (doc.application.platformName) return l(doc.application.platformName)
    try {
      return doc.application.externalUrl ? new URL(doc.application.externalUrl).hostname.replace(/^www\./, '') : ''
    } catch {
      return ''
    }
  }
}

/** The one "Start service" action (detail page, apply page, phone bar): gold primary, new-tab marker for external services. */
export function StartServiceLink({ doc, size = 'base', full = false, hasDraft = false }: { doc: ServiceDocument; size?: 'base' | 'lg'; full?: boolean; hasDraft?: boolean }) {
  const { t } = useLocale()
  const external = doc.application.mode === 'external'
  const href = external ? doc.application.externalUrl : `/services/${doc.slug}/apply`
  if (!href) return null
  return (
    <AegovLink
      href={localePath(href)}
      target={external ? '_blank' : undefined}
      rel={external ? 'noopener noreferrer' : undefined}
      appearance="solid"
      variant="primary"
      size={size}
      isFull={full}
    >
      {hasDraft && !external ? t('detail.continueDraft') : t('detail.startService')}
      {external ? <ArrowUpEndIcon className="size-5" /> : <ArrowEndIcon className="size-5" />}
      {external && <span className="sr-only"> ({t('detail.opensNewTab')})</span>}
    </AegovLink>
  )
}

/** What happens next: names the platform an external service continues on and how to sign in there. */
export function HandoffNote({ doc, className }: { doc: ServiceDocument; className?: string }) {
  const { t } = useLocale()
  const platform = usePlatformName()(doc)
  if (doc.application.mode !== 'external') return <p className={className}>{t('detail.internalNote')}</p>
  return (
    <p className={className}>
      {platform ? t('detail.handoffNamed', { platform }) : t('detail.handoffUnnamed')} {t('detail.opensNewTabSentence')}
      {doc.application.requiresLogin ? ` ${t('detail.handoffUaePass')}` : ''}
    </p>
  )
}
