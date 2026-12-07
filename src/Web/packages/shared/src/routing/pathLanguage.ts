import i18n from 'i18next'

/**
 * Language in the address (`/en/services/…`, `/ar/services/…`), for apps that opt in (the portal; roadmap 4b).
 *
 * The router never sees the prefix: it runs on a stand-in `window` whose `location` reads the address without it and
 * whose `history` writes it back. So routes, `navigate('/x')`, `useLocation().pathname` and sign-in return paths stay
 * language-free, and switching language rewrites only the prefix: nothing re-mounts and a half-filled form keeps its
 * data. Raw links (`<a href>`, AEGOV links) use `localePath()` so a copied link opens in the language it was copied in.
 * The languages come from the database settings, so a third language needs no code change.
 */

let languageCodes: () => string[] = () => []
let enabled = false

/** Paths that stay without a language: the identity provider returns to a fixed address. */
const UNPREFIXED = ['/auth/callback']

export function enablePathLanguage(codes: () => string[]) {
  languageCodes = codes
  enabled = true
}

export function isPathLanguageEnabled() {
  return enabled
}

/** `/ar/services/x` → `{ lang: 'ar', path: '/services/x' }`; an address without an enabled language → `{ path }`. */
export function splitLanguage(pathname: string): { lang?: string; path: string } {
  const m = /^\/([^/]+)(\/.*)?$/.exec(pathname)
  if (m && languageCodes().includes(m[1])) return { lang: m[1], path: m[2] || '/' }
  return { path: pathname }
}

/** The current address as the app sees it: without the language (unchanged when path languages are off). */
export function appPath(pathname = window.location.pathname): string {
  return enabled ? splitLanguage(pathname).path : pathname
}

export function isUnprefixed(path: string) {
  return UNPREFIXED.some((p) => path === p || path.startsWith(`${p}/`))
}

/**
 * An app path (`/services/x?q=1#h`) as a link in a language (the current one by default): `/en/services/x?q=1#h`.
 * Unchanged when path languages are off, for other origins, and for paths that already carry a language.
 */
export function localePath(to: string, lang: string = i18n.language): string {
  if (!enabled || !to.startsWith('/') || to.startsWith('//')) return to
  const url = new URL(to, 'http://x')
  if (splitLanguage(url.pathname).lang || isUnprefixed(url.pathname) || url.pathname.startsWith('/api/')) return to
  return `/${lang}${url.pathname === '/' ? '' : url.pathname}${url.search}${url.hash}`
}

/** The stand-in window React Router's browser history runs on (`createBrowserRouter(routes, { window })`). */
export function languageWindow(): Window {
  const real = window
  const write = (url: string | URL | null | undefined) => {
    if (url == null) return url
    const u = new URL(String(url), real.location.href)
    return u.origin === real.location.origin ? localePath(u.pathname + u.search + u.hash) : String(url)
  }
  const location = {
    get pathname() {
      return appPath(real.location.pathname)
    },
    get search() {
      return real.location.search
    },
    get hash() {
      return real.location.hash
    },
    get origin() {
      return real.location.origin
    },
    get host() {
      return real.location.host
    },
    get protocol() {
      return real.location.protocol
    },
    get href() {
      return real.location.origin + appPath(real.location.pathname) + real.location.search + real.location.hash
    },
    assign: (url: string | URL) => real.location.assign(write(url) as string),
    replace: (url: string | URL) => real.location.replace(write(url) as string),
    reload: () => real.location.reload(),
  }
  const history = {
    get state() {
      return real.history.state
    },
    get length() {
      return real.history.length
    },
    pushState: (data: unknown, unused: string, url?: string | URL | null) => real.history.pushState(data, unused, write(url)),
    replaceState: (data: unknown, unused: string, url?: string | URL | null) => real.history.replaceState(data, unused, write(url)),
    go: (delta?: number) => real.history.go(delta),
    back: () => real.history.back(),
    forward: () => real.history.forward(),
  }
  return new Proxy(real, {
    get(target, key) {
      if (key === 'location') return location
      if (key === 'history') return history
      const value = Reflect.get(target, key, target)
      // Methods (addEventListener, scrollTo…) run against the real window; classes (URL…) are returned as they are.
      return typeof value === 'function' && value.prototype === undefined ? value.bind(target) : value
    },
  })
}
