import { AegovAvatar, AegovButton, AegovDropdown, AegovHeader, AegovLink, AegovNavbar, AegovNavbarItem, AegovTooltip } from '@aegov/designsystem-react'
import { LanguageSwitch, displayName, useLocale } from '@dsp/shared'
import { AccessibilityIcon, ArrowStartIcon, BellIcon, SearchIcon, BrandLogo, BuildingsIcon, CertificateIcon, ChevronDownIcon, HomeIcon, IdCardIcon, SignOutIcon, SquaresIcon, UserIcon, TrayIcon, cn } from '@dsp/ui'
import { useCallback, useEffect, useRef, useState } from 'react'
import { useAuth } from 'react-oidc-context'
import { useLocation } from 'react-router'
import { NotificationsBell } from './NotificationsBell'
import { SearchButton, SearchPalette } from './SearchPalette'
import { ServicesMegaMenu } from './ServicesMegaMenu'

/**
 * Avatar initials. Latin names take two ("SA"). Arabic letters join, so two Arabic initials side by side read as a
 * word ("سأ"); Arabic names take only the first letter, as Arabic interfaces do.
 */
function initials(name: string) {
  const words = name.trim().split(/\s+/).filter(Boolean)
  if (!words.length) return ''
  if (/\p{Script=Arabic}/u.test(name)) return Array.from(words[0])[0]
  return words.slice(0, 2).map((w) => Array.from(w)[0]).join('').toUpperCase()
}

function useAccount() {
  const auth = useAuth()
  const { t, lang } = useLocale()
  const { pathname } = useLocation()
  const name = displayName(auth.user, lang)
  const email = typeof auth.user?.profile.email === 'string' ? auth.user.profile.email : undefined
  const links = [
    { href: '/applications', Icon: TrayIcon, label: t('nav.myApplications') },
    { href: '/notifications', Icon: BellIcon, label: t('nav.notifications') },
    { href: '/entities', Icon: BuildingsIcon, label: t('entitiesX.nav') },
    { href: '/licences', Icon: IdCardIcon, label: t('account.records') },
    { href: '/certificates', Icon: CertificateIcon, label: t('certificatesX.nav') },
  ]
  const currentHref = links.find((l) => pathname.startsWith(l.href))?.href
  return { auth, name, email, links, currentHref }
}

function Avatar({ name, size = 'sm' }: { name: string; size?: 'sm' | 'lg' }) {
  return (
    <AegovAvatar appearance="rounded" size={size === 'sm' ? 'sm' : 'base'} aria-hidden="true">
      {/* The link-style button's hover underline is not drawn through atomic inline boxes; the outer span is the
          avatar's flex item, so the inner one stays inline-block. */}
      <span>
        <span className="inline-block">{initials(name)}</span>
      </span>
    </AegovAvatar>
  )
}

/** Profile card, account links and sign out: the account dropdown and the drawer share it (the drawer adds notifications). */
function AccountPanel({ withNotifications = false }: { withNotifications?: boolean }) {
  const { t } = useLocale()
  const { auth, name, email, links: allLinks, currentHref } = useAccount()
  // The header's bell covers notifications; only the phone drawer (no bell there) lists them.
  const links = withNotifications ? allLinks : allLinks.filter((l) => l.href !== '/notifications')
  return (
    <div className="flex flex-col gap-1">
      <div className="mb-1 flex items-center gap-3 rounded-lg bg-aeblack-50 px-3 py-2.5">
        <Avatar name={name} size="lg" />
        <div className="min-w-0">
          <p className="truncate font-semibold text-aeblack-800">{name}</p>
          {email && <p className="truncate text-sm text-aeblack-500" dir="ltr">{email}</p>}
        </div>
      </div>
      {links.map(({ href, Icon, label }) => (
        <AegovLink
          key={href}
          href={href}
          isBold={false}
          aria-current={href === currentHref ? 'page' : undefined}
          extraClass={cn('flex! min-h-10 items-center gap-3 rounded-lg px-2 py-1 no-underline! hover:bg-aeblack-50', href === currentHref ? 'bg-primary-50 font-semibold text-primary-800!' : 'text-aeblack-800!')}
        >
          <span aria-hidden="true" className="grid size-7 place-items-center rounded-lg bg-primary-50 text-primary-700">
            <Icon className="size-4" />
          </span>
          {label}
        </AegovLink>
      ))}
      <div className="mt-1 border-t border-aeblack-100 pt-1">
        <AegovButton className="menu-row menu-row-danger" appearance="link" variant="neutral-max" size="sm" isFull isBold={false} onAegovButtonClick={() => void auth.signoutRedirect()}>
          <span aria-hidden="true" className="grid size-7 place-items-center rounded-lg bg-aered-50 text-aered-700">
            <SignOutIcon className="size-4" />
          </span>
          {t('auth.logout')}
        </AegovButton>
      </div>
    </div>
  )
}

/** Where "Sign in" leads: the sign-in page, which returns here afterwards. */
function useSignInHref() {
  const location = useLocation()
  const here = location.pathname + location.search
  return here.startsWith('/sign-in') || here.startsWith('/dev/sign-in') ? `${location.pathname}${location.search}` : `/sign-in?returnTo=${encodeURIComponent(here)}`
}

/**
 * Signed out: a "Sign in" navigation item, styled like Home and Services (hover, gold underline while on the
 * sign-in page), opening the sign-in page where the UAE PASS button lives. Signed in: the account chip and dropdown.
 */
function AccountArea({ placement = 'bar' }: { placement?: 'bar' | 'drawer' }) {
  const { auth, name } = useAccount()
  const [open, setOpen] = useState(false)
  const { t } = useLocale()
  const { pathname } = useLocation()
  const signInHref = useSignInHref()

  if (!auth.isAuthenticated) {
    const active = pathname.startsWith('/sign-in') || pathname.startsWith('/dev/sign-in')
    return placement === 'drawer' ? (
      <AegovLink href={signInHref} isBold={false} aria-current={active ? 'page' : undefined} extraClass={cn('flex min-h-12 items-center gap-3 rounded-lg px-3 text-lg no-underline!', active ? 'bg-primary-50 font-semibold text-primary-800!' : 'text-aeblack-800! hover:bg-aeblack-50')}>
        <UserIcon className={cn('size-5', active ? 'text-primary-700' : 'text-aeblack-500')} weight={active ? 'fill' : 'regular'} />
        {t('signIn.header')}
      </AegovLink>
    ) : (
      <AegovNavbar key={active ? 'on' : 'off'} labelNav={t('signIn.header')} size="sm lg:base">
        <AegovNavbarItem href={signInHref} isActive={active}>
          <span slot="icon-start">
            <UserIcon className="size-5" weight={active ? 'fill' : 'regular'} />
          </span>
          {t('signIn.header')}
        </AegovNavbarItem>
      </AegovNavbar>
    )
  }
  return (
    // Opens on click (the standard for account menus); the chevron turns like AEGOV's navbar chevron.
    <AegovDropdown align="end" onAegovDropdownOpen={() => setOpen(true)} onAegovDropdownClose={() => setOpen(false)}>
      <AegovButton appearance="link" variant="neutral-max" size="sm" isBold={false} aria-label={`${t('nav.account')}: ${name}`}>
        <Avatar name={name} />
        {/* Nested inline-block: the link-style button's hover underline isn't drawn through atomic inline boxes. */}
        <span>
          <span className="inline-block max-w-36 truncate align-middle">{name}</span>
        </span>
        <ChevronDownIcon className={cn('size-4 text-aeblack-500 transition-transform duration-200', open && 'rotate-180')} />
      </AegovButton>
      <div slot="dropdown-content" className="w-72 p-2 motion-safe:animate-drop-in">
        <AccountPanel />
      </div>
    </AegovDropdown>
  )
}

/** Top-bar and drawer link to the accessibility page (statement and display settings). */
function AccessibilityLink({ className, labelClassName }: { className?: string; labelClassName?: string }) {
  const { t } = useLocale()
  return (
    <a href="/accessibility" className={className}>
      <AccessibilityIcon aria-hidden="true" className="size-4" />
      <span className={labelClassName}>{t('a11y.button')}</span>
    </a>
  )
}

/**
 * Mandatory UAE government header (aegov-header, ministry variant), AEGOV components throughout: the official top
 * bar with the site utilities (accessibility, language) as plain links in its actions slot, then one brand row
 * (logo and Global Star Rating badge, navigation, main-site link, search, notifications, account). The drawer
 * repeats everything below the collapse breakpoint.
 */
export function PortalHeader() {
  const { t, lang } = useLocale()
  const auth = useAuth()
  const { pathname } = useLocation()
  // AEGOV workaround: aegov-navbar-item doesn't clear aria-current (its active styling) when isActive turns false
  // on the item that owns a dropdown, so the navbar is remounted whenever the active section changes.
  const section = pathname === '/' ? 'home' : pathname.startsWith('/services') ? 'services' : 'other'
  const navKey = `${auth.isAuthenticated ? 'in' : 'out'}-${section}`

  // Search palette: header button, Ctrl/⌘ + K, or "/" when not typing in a field. Focus returns to where it was.
  const [searchOpen, setSearchOpen] = useState(false)
  const returnFocus = useRef<Element | null>(null)
  const openSearch = useCallback(() => {
    returnFocus.current = document.activeElement
    setSearchOpen(true)
  }, [])
  const closeSearch = useCallback(() => {
    setSearchOpen(false)
    const el = returnFocus.current as HTMLElement | null
    window.setTimeout(() => el?.focus?.(), 0)
  }, [])
  useEffect(() => {
    const onKey = (e: KeyboardEvent) => {
      const target = e.composedPath()[0] as HTMLElement | undefined
      const typing = !!target && (target.isContentEditable || ['INPUT', 'TEXTAREA', 'SELECT'].includes(target.tagName))
      if ((e.key === 'k' || e.key === 'K') && (e.ctrlKey || e.metaKey)) {
        e.preventDefault()
        openSearch()
      } else if (e.key === '/' && !typing && !e.ctrlKey && !e.metaKey && !e.altKey) {
        e.preventDefault()
        openSearch()
      }
    }
    window.addEventListener('keydown', onKey)
    return () => window.removeEventListener('keydown', onKey)
  }, [openSearch])

  const mac = typeof navigator !== 'undefined' && /Mac|iPhone|iPad/.test(navigator.platform)
  const drawerRow = 'flex min-h-12 items-center gap-3 rounded-lg px-3 text-lg no-underline!'

  return (
    <>
      <AegovHeader
        key={lang}
        className="dsp-sheen"
        variant="ministry"
        gsrStars={4}
        entityName={t('entity.name')}
        entityDomain="https://www.moet.gov.ae"
        logoLabel={t('entity.logoAlt')}
        labelMenu={t('nav.main')}
        labelMenuClose={t('common.cancel')}
        isSticky
      >
        {/* Official top bar utilities: plain links, as the AEGOV header pattern defines them. */}
        <nav slot="actions" aria-label={t('header.utilities')} className="hidden sm:inline">
          <ul className="m-0 flex list-none items-center justify-end gap-6 p-0">
            <li>
              <AccessibilityLink className="inline-flex h-5 items-center gap-2 text-sm! text-aeblack-100! focus-visible:text-aeblack-800! no-underline" labelClassName="hidden lg:inline" />
            </li>
            <li>
              <LanguageSwitch variant="topbar" />
            </li>
          </ul>
        </nav>
        {/* AEGOV's own logo steps (48, 64, 72 px); repeated here because Tailwind's img reset outranks ::slotted sizing. */}
        <BrandLogo slot="logo" lang={lang} alt={t('entity.logoAlt')} className="h-12 sm:h-16 lg:h-18" />
        <div slot="search" className="flex justify-end">
        {/* Back to the ministry's main website (design-system docs pattern: stacked arrow and label), in the logo row. */}
        <AegovLink href="https://www.moet.gov.ae" isBold={false} aria-label={t('header.mainSiteLabel')} extraClass="group flex! min-h-11 shrink-0 flex-col items-center justify-center px-2 text-xs! text-aeblack-600! no-underline!">
          {/* The arrow slides toward the edge it points to (mirrored in RTL). */}
          <ArrowStartIcon aria-hidden="true" className="size-5 transition-transform duration-200 ease-out motion-safe:group-hover:-translate-x-1 motion-safe:rtl:group-hover:translate-x-1" />
          {t('header.mainSite')}
        </AegovLink>
        </div>
        {/* Navigation row (AEGOV's own layout): the active item's underline sits on the header's bottom edge. */}
        <div slot="navigation">
        <AegovNavbar key={navKey} labelNav={t('nav.main')} size="sm lg:base" gap="gap-2 lg:gap-3">
          <AegovNavbarItem href="/" isActive={section === 'home'}>
            <span slot="icon-start">
              <HomeIcon className="size-5" weight={section === 'home' ? 'fill' : 'regular'} />
            </span>
            {t('nav.home')}
          </AegovNavbarItem>
          <AegovNavbarItem href="/services" isActive={section === 'services'}>
            <span slot="icon-start">
              <SquaresIcon className="size-5" weight={section === 'services' ? 'fill' : 'regular'} />
            </span>
            {t('nav.services')}
            <AegovDropdown slot="dropdown" trigger="hover" position="bottom" align="center">
              <div slot="dropdown-content">
                <ServicesMegaMenu />
              </div>
            </AegovDropdown>
          </AegovNavbarItem>
        </AegovNavbar>
        </div>
        <div slot="secondary-actions" className="flex items-center gap-3">
          <AegovTooltip content={`${t('palette.open')} (${mac ? '⌘K' : 'Ctrl K'})`} position="bottom">
            <AegovButton className="group" appearance="link" variant="neutral-max" size="sm" isIcon aria-label={t('palette.open')} aria-keyshortcuts={mac ? 'Meta+K' : 'Control+K'} onAegovButtonClick={openSearch}>
              <SearchIcon className="size-5 transition-transform duration-200 ease-out motion-safe:group-hover:-translate-y-0.5" />
            </AegovButton>
          </AegovTooltip>
          {auth.isAuthenticated && <NotificationsBell />}
          <AccountArea />
        </div>
        <div slot="mobile-content" className="flex flex-col gap-5 p-4">
          <SearchButton onOpen={openSearch} />
          <nav aria-label={t('nav.main')}>
            <ul className="flex flex-col gap-1">
              {[
                { href: '/', label: t('nav.home'), Icon: HomeIcon, active: section === 'home' },
                { href: '/services', label: t('nav.services'), Icon: SquaresIcon, active: section === 'services' },
              ].map(({ href, label, Icon, active }) => (
                <li key={href}>
                  <AegovLink href={href} isBold={false} aria-current={active ? 'page' : undefined} extraClass={cn(drawerRow, active ? 'bg-primary-50 font-semibold text-primary-800!' : 'text-aeblack-800! hover:bg-aeblack-50')}>
                    <Icon className={cn('size-5', active ? 'text-primary-700' : 'text-aeblack-500')} weight={active ? 'fill' : 'regular'} />
                    {label}
                  </AegovLink>
                </li>
              ))}
            </ul>
          </nav>
          <div className="flex flex-wrap items-center gap-2 border-y border-aeblack-100 py-3">
            <LanguageSwitch />
            <AccessibilityLink className="inline-flex min-h-10 items-center gap-2 rounded-lg px-3 font-semibold text-aeblack-800! no-underline! hover:bg-aeblack-50" />
          </div>
          {auth.isAuthenticated ? <AccountPanel withNotifications /> : <AccountArea placement="drawer" />}
        </div>
      </AegovHeader>
      <SearchPalette open={searchOpen} onClose={closeSearch} />
    </>
  )
}
