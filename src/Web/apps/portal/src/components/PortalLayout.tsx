import { PageTitleProvider, localePath, useLocale, type PageTitleRoutes } from '@dsp/shared'
import { PageContainer, SkeletonDetail } from '@dsp/ui'
import { Suspense, useEffect } from 'react'
import { Outlet, ScrollRestoration, useLocation } from 'react-router'
import { PageFeedback } from './PageFeedback'
import { PortalFooter } from './PortalFooter'
import { PortalHeader } from './PortalHeader'
import { PrintHeader } from './PrintHeader'

/**
 * Sticky header geometry.
 * - `--dsp-header-offset`: exact (sub-pixel) height of the official top bar + brand row, so the navigation row stays
 *   pinned (AEGOV rounds its own offset to whole pixels, which let a strip of content show above the stuck row).
 * - `--dsp-sticky-top`: visible bottom edge of the header. Full-width sticky bars (catalogue filter bar) sit flush under
 *   it (`top-sticky`); side panels ("On this page", "Ready to apply?") keep a gap (`top-sticky-gap`). Not rounded, for
 *   the same reason.
 */
function useStickyHeaderOffset() {
  useEffect(() => {
    let frame = 0
    const root = document.documentElement
    const update = () => {
      frame = 0
      const header = document.querySelector('aegov-header')
      if (!header) return root.style.setProperty('--dsp-sticky-top', '0px')
      const box = header.getBoundingClientRect()
      const nav = header.shadowRoot?.querySelector<HTMLElement>('.header__nav-row')
      const navBox = nav?.getBoundingClientRect()
      // Below the collapse breakpoint the nav row is hidden: the whole header (brand row) stays visible.
      if (navBox && navBox.height > 0) root.style.setProperty('--dsp-header-offset', `${navBox.top - box.top}px`)
      else root.style.removeProperty('--dsp-header-offset')
      root.style.setProperty('--dsp-sticky-top', `${Math.max(0, box.bottom)}px`)
    }
    const schedule = () => {
      if (!frame) frame = requestAnimationFrame(update)
    }
    const resize = new ResizeObserver(schedule)
    const observe = () => {
      const header = document.querySelector('aegov-header')
      if (!header) return false
      resize.observe(header)
      header.shadowRoot?.querySelectorAll('aegov-header-banner, .header__brand-row, .header__nav-row').forEach((el) => resize.observe(el))
      return true
    }
    // The header renders asynchronously (custom element): retry briefly until its rows exist.
    let tries = 0
    const wait = window.setInterval(() => {
      if (observe() || ++tries > 20) window.clearInterval(wait)
    }, 150)
    update()
    window.addEventListener('scroll', schedule, { passive: true })
    window.addEventListener('resize', schedule)
    void document.fonts?.ready.then(schedule)
    return () => {
      window.clearInterval(wait)
      resize.disconnect()
      window.removeEventListener('scroll', schedule)
      window.removeEventListener('resize', schedule)
      if (frame) cancelAnimationFrame(frame)
    }
  }, [])
}

/** Static tab title per route (pages with a data-driven name refine it with usePageTitle). */
const TITLES: PageTitleRoutes = [
  ['/', null],
  ['/services', 'pageTitle.services'],
  ['/services/:slug', 'pageTitle.service'],
  ['/services/:slug/apply', 'pageTitle.apply'],
  ['/applications', 'pageTitle.myApplications'],
  ['/applications/:id', 'pageTitle.application'],
  ['/applications/:id/correct', 'pageTitle.correct'],
  ['/notifications', 'pageTitle.notifications'],
  ['/entities', 'pageTitle.entities'],
  ['/entities/register/:typeCode', 'pageTitle.registerEntity'],
  ['/entities/:id', 'pageTitle.entity'],
  ['/licences', 'pageTitle.licences'],
  ['/licences/:id', 'pageTitle.licence'],
  ['/certificates', 'pageTitle.certificates'],
  ['/verify/*', 'verifyX.title'],
  ['/accessibility', 'pageTitle.accessibility'],
  ['/privacy', 'pageTitle.privacy'],
  ['/terms', 'pageTitle.terms'],
  ['/sitemap', 'pageTitle.sitemap'],
  ['/sign-in', 'pageTitle.signIn'],
  ['/dev/sign-in', 'pageTitle.signIn'],
  ['/auth/callback', 'pageTitle.signIn'],
  ['/dev/form-demo', 'pageTitle.formDemo'],
  ['*', 'pageTitle.notFound'],
]

/**
 * `<link rel="alternate" hreflang>` for every enabled language, plus `x-default` (the address without a language, which
 * sends each visitor to their own), so search engines index the page in each language (roadmap 4b).
 */
function useLanguageAlternates() {
  const { languages } = useLocale()
  const { pathname, search } = useLocation()
  useEffect(() => {
    const origin = window.location.origin
    const links = [
      ...languages.map((l) => ({ hreflang: l.code, href: origin + localePath(pathname + search, l.code) })),
      { hreflang: 'x-default', href: origin + pathname + search },
    ].map(({ hreflang, href }) => {
      const link = document.createElement('link')
      link.rel = 'alternate'
      link.hreflang = hreflang
      link.href = href
      link.dataset.dsp = 'alternate'
      document.head.appendChild(link)
      return link
    })
    return () => links.forEach((l) => l.remove())
  }, [languages, pathname, search])
}

export function PortalLayout() {
  const { t } = useLocale()
  useStickyHeaderOffset()
  useLanguageAlternates()
  return (
    <PageTitleProvider routes={TITLES}>
    <div className="flex min-h-screen flex-col bg-whitely-200 print:bg-whitely-50">
      {/* Skip link: first focusable element, visible on focus, AA in both appearances (the AEGOV banner's own
          skip link renders gold-600 text inside its shadow root at 4.3:1, which can't be restyled). */}
      <a
        href="#main-content"
        className="sr-only z-50 rounded-lg bg-aeblack-800 px-4 py-3 font-semibold text-whitely-50 no-underline focus:not-sr-only focus:fixed focus:start-4 focus:top-4 focus:outline-2 focus:outline-offset-2 focus:outline-primary-600"
        onClick={(e) => {
          const main = document.getElementById('main-content')
          if (!main) return
          e.preventDefault()
          if (!main.hasAttribute('tabindex')) main.setAttribute('tabindex', '-1')
          main.focus({ preventScroll: true })
          // Keep the start of the content below the sticky header.
          const offset = Number.parseFloat(getComputedStyle(document.documentElement).getPropertyValue('--dsp-sticky-top')) || 0
          window.scrollTo({ top: Math.max(0, main.getBoundingClientRect().top + window.scrollY - offset) })
        }}
      >
        {t('common.skipToContent')}
      </a>
      <PortalHeader />
      <PrintHeader />
      <div className="flex-1">
        <Suspense
          fallback={
            <PageContainer className="pt-4">
              <SkeletonDetail />
            </PageContainer>
          }
        >
          <Outlet />
        </Suspense>
      </div>
      <PageFeedback />
      <PortalFooter />
      <ScrollRestoration />
    </div>
    </PageTitleProvider>
  )
}
