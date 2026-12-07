import type { TFunction } from 'i18next'
import { createContext, useCallback, useContext, useEffect, useMemo, useState, type ReactNode } from 'react'
import { matchPath, useLocation } from 'react-router'
import { useLocale } from '../i18n/useLocale'

/*
 * Browser tab titles (DESIGN.md, "Page titles"): "<page> | <site> | <ministry>", or "<site> | <ministry>" on the home
 * page. Every part is UI text (`app.ministry`, `app.siteName`, `app.titleFormat`, `app.titleFormatHome`, and the
 * `pageTitle.*` names), so the back office edits them like any other string; nothing is hard-coded here.
 *
 * The app layout wraps its routes in <PageTitleProvider routes={...}> with a static title per route pattern, so no
 * page is ever untitled. A page whose name is data (a service, an application reference) calls
 * usePageTitle(name), which overrides the route title while the page is mounted. Error screens name the error
 * (LoadProblem in a page, formatPageTitle in the router's error element, which renders outside the provider).
 */

/** Route pattern (React Router syntax) to the i18n key of its page name; `null` marks the home page. */
export type PageTitleRoutes = Array<[pattern: string, key: string | null]>

type Slot = 'page' | 'error'
const SetOverride = createContext<(slot: Slot, title: string | undefined) => void>(() => {})


/** The full tab title for a page name (home page when undefined). Also for screens outside the provider. */
export function formatPageTitle(t: TFunction, page?: string): string {
  const site = t('app.siteName')
  const ministry = t('app.ministry')
  return page ? t('app.titleFormat', { page, site, ministry }) : t('app.titleFormatHome', { site, ministry })
}

export function PageTitleProvider({ routes, children }: { routes: PageTitleRoutes; children: ReactNode }) {
  const { t, lang } = useLocale()
  const { pathname } = useLocation()
  const [override, setOverride] = useState<{ page?: string; error?: string }>({})
  const set = useCallback((slot: Slot, title: string | undefined) => setOverride((o) => (o[slot] === title ? o : { ...o, [slot]: title })), [])

  const routeKey = useMemo(() => {
    const hit = routes.find(([pattern]) => matchPath({ path: pattern, end: true }, pathname))
    return hit ? hit[1] : undefined
  }, [routes, pathname])

  useEffect(() => {
    // An error screen names the error; otherwise the page's own name, else the route's.
    document.title = formatPageTitle(t, override.error ?? override.page ?? (routeKey ? t(routeKey) : undefined))
  }, [t, lang, routeKey, override])

  return <SetOverride.Provider value={set}>{children}</SetOverride.Provider>
}

/**
 * Name this page in the tab title (e.g. the service name). Pass undefined while the name is loading.
 * Error screens inside a page (not found, failed to load) pass `{ error: true }`: their title wins over the page's.
 */
export function usePageTitle(page: string | undefined, options?: { error?: boolean }) {
  const set = useContext(SetOverride)
  const slot: Slot = options?.error ? 'error' : 'page'
  useEffect(() => {
    set(slot, page || undefined)
    return () => set(slot, undefined)
  }, [page, slot, set])
}
