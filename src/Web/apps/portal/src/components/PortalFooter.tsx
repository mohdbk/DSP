import { AegovFooter, AegovLink } from '@aegov/designsystem-react'
import { useLocale, localePath } from '@dsp/shared'
import { ArrowEndIcon, BrandLogo, ExternalIcon, IconTile, SquaresIcon, TrayIcon } from '@dsp/ui'

const CURRENT_YEAR = new Date().getFullYear()

interface FooterLink {
  href: string
  label: string
  external?: boolean
}

/**
 * Mandatory UAE government footer (aegov-footer), slots authored as AEGOV documents them: the highlights card (our
 * own card, as the component expects) beside the Tawasul / contact card, the brand column, three link columns
 * (`.aegov-footer__group` + h2 + ul, collapsible on phones) and the copyright / legal bar.
 */
export function PortalFooter() {
  const { t, lang } = useLocale()
  const columns: Array<{ title: string; links: FooterLink[] }> = [
    {
      title: t('footer.services'),
      links: [
        { href: '/services', label: t('footer.catalogue') },
        { href: '/verify', label: t('verifyX.title') },
        { href: '/sitemap', label: t('legal.sitemap') },
      ],
    },
    {
      title: t('footerX.account'),
      links: [
        { href: '/applications', label: t('footer.myApplications') },
        { href: '/entities', label: t('entitiesX.nav') },
        { href: '/licences', label: t('account.records') },
        { href: '/certificates', label: t('certificatesX.nav') },
      ],
    },
    {
      title: t('footerX.help'),
      links: [
        { href: 'tel:8001222', label: t('footer.contact') },
        { href: '/accessibility', label: t('footer.accessibility') },
        { href: 'https://www.moet.gov.ae', label: t('footerX.about'), external: true },
      ],
    },
  ]
  return (
    <AegovFooter
      key={lang}
      entityContactNumber="800 1222"
      entityContactNumberLabel={t('footerX.contactLabel')}
      entityContactHref="tel:8001222"
      entityEmail="info@economy.ae"
      entityEmailLabel={t('footerX.emailLabel')}
    >
      {/* Highlights: AEGOV leaves the start-side card to the site ("author-owned"): a soft gold card, outline
          and link actions only, so the page's owed action stays its one solid gold button. */}
      <div slot="highlights" className="flex h-full flex-col justify-center gap-4 rounded-xl border border-primary-100 bg-primary-50 p-6 sm:p-8">
        <IconTile icon={SquaresIcon} className="bg-whitely-50" />
        <div>
          <h2 className="text-xl font-bold text-aeblack-800">{t('footerX.highlightTitle')}</h2>
          <p className="mt-2 max-w-md text-aeblack-600">{t('footerX.highlightText')}</p>
        </div>
        <div className="flex flex-wrap gap-3">
          <AegovLink className="group/cta" href={localePath('/services')} appearance="outline" variant="primary" size="sm">
            {t('footerX.highlightServices')}
            <ArrowEndIcon className="size-4 transition-transform duration-200 ease-out motion-safe:group-hover/cta:translate-x-1 motion-safe:rtl:group-hover/cta:-translate-x-1" />
          </AegovLink>
          <AegovLink href={localePath('/applications')} appearance="link" variant="primary" size="sm">
            <TrayIcon className="size-4" />
            {t('footerX.highlightTrack')}
          </AegovLink>
        </div>
      </div>
      <div slot="brand">
        <BrandLogo lang={lang} alt={t('entity.logoAlt')} className="h-13" />
        {/* This footer belongs to the Digital Services Platform, not the ministry's main website. */}
        <p className="mt-5 font-bold text-aeblack-800">{t('app.name')}</p>
        <p className="mt-1 max-w-sm leading-relaxed text-aeblack-600">{t('footerX.tagline')}</p>
      </div>
      {columns.map((col) => (
        <div key={col.title} className="aegov-footer__group">
          <h2>{col.title}</h2>
          <ul>
            {col.links.map((l) => (
              <li key={l.href}>
                {/* 44 px touch targets on phones (WCAG 2.5.8). */}
                <a href={localePath(l.href)} className="group/link inline-flex min-h-11 items-center gap-1.5" {...(l.external ? { target: '_blank', rel: 'noopener noreferrer' } : {})}>
                  {l.label}
                  {l.external && (
                    <>
                      <ExternalIcon aria-hidden="true" className="size-4 transition-transform duration-200 ease-out motion-safe:group-hover/link:-translate-y-0.5 motion-safe:group-hover/link:translate-x-0.5 motion-safe:rtl:group-hover/link:-translate-x-0.5" />
                      <span className="sr-only">{t('footerX.newTab')}</span>
                    </>
                  )}
                </a>
              </li>
            ))}
          </ul>
        </div>
      ))}
      <p slot="copyright">
        {t('footerX.copyright', { year: CURRENT_YEAR })}
      </p>
      <div slot="legal">
        <a href={localePath('/privacy')} className="inline-flex min-h-11 items-center">{t('footer.privacy')}</a>
        <a href={localePath('/terms')} className="inline-flex min-h-11 items-center">{t('footer.terms')}</a>
        <a href={localePath('/accessibility')} className="inline-flex min-h-11 items-center">{t('legal.accessibilityTitle')}</a>
        <a href={localePath('/sitemap')} className="inline-flex min-h-11 items-center">{t('legal.sitemap')}</a>
      </div>
    </AegovFooter>
  )
}
