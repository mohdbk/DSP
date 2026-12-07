import { useEffect } from 'react'
import { useNavigate } from 'react-router'

/**
 * Client-side routing for AEGOV components.
 * `aegov-link`, `aegov-navbar-item`, `aegov-breadcrumbs-item`, footer links etc. render real
 * `<a href>` elements (inside their shadow roots). This listens for same-origin, unmodified clicks on any
 * such anchor (found through `composedPath()`) and hands the URL to React Router instead of a page load.
 * Navigations use the View Transitions API (see theme.css; off under reduced motion).
 * Skipped: other origins, `target`/`download` anchors, `/api/` and `/dev/token`, same-page `#hash` jumps.
 */
export function useAegovRouterLinks() {
  const navigate = useNavigate()
  useEffect(() => {
    const onClick = (event: MouseEvent) => {
      if (event.defaultPrevented || event.button !== 0 || event.metaKey || event.ctrlKey || event.shiftKey || event.altKey) return
      const anchor = event.composedPath().find((n): n is HTMLAnchorElement => n instanceof HTMLAnchorElement && !!n.getAttribute('href'))
      if (!anchor || anchor.hasAttribute('download')) return
      if (anchor.target && anchor.target !== '_self') return
      const url = new URL(anchor.href, window.location.href)
      if (url.origin !== window.location.origin) return
      if (url.pathname.startsWith('/api/') || url.pathname === '/dev/token') return
      if (url.hash && url.pathname === window.location.pathname && url.search === window.location.search) return
      event.preventDefault()
      navigate(url.pathname + url.search + url.hash, { viewTransition: true })
    }
    document.addEventListener('click', onClick)
    return () => document.removeEventListener('click', onClick)
  }, [navigate])
}
