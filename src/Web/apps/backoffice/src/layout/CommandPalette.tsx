import { backofficeApi, useDebouncedValue, useLocale, type BackofficeApplicationSummary } from '@/shared'
import { FileTextIcon, MagnifyingGlassIcon } from '@phosphor-icons/react'
import { useEffect, useState } from 'react'
import { useNavigate } from 'react-router'
import { P } from '@/access/permissions'
import { useAccess } from '@/access/useAccess'
import { Button } from '@/components/ui/button'
import { CommandDialog, CommandEmpty, CommandGroup, CommandInput, CommandItem, CommandList, CommandShortcut } from '@/components/ui/command'
import { NAV } from './nav'

const isMac = typeof navigator !== 'undefined' && /Mac|iPhone|iPad/.test(navigator.platform)

/** ⌘K / Ctrl+K: jump to a page or to an application by reference (searches GET /api/backoffice/applications). */
export function CommandPalette() {
  const { t, l } = useLocale()
  const { has } = useAccess()
  const navigate = useNavigate()
  const [open, setOpen] = useState(false)
  const [query, setQuery] = useState('')
  const q = useDebouncedValue(query.trim(), 250)
  const [results, setResults] = useState<{ q: string; items: BackofficeApplicationSummary[] }>()
  const canApps = has(P.applicationsView)

  useEffect(() => {
    const onKey = (e: KeyboardEvent) => {
      if (e.key.toLowerCase() === 'k' && (e.metaKey || e.ctrlKey)) {
        e.preventDefault()
        setOpen((o) => !o)
      }
    }
    document.addEventListener('keydown', onKey)
    return () => document.removeEventListener('keydown', onKey)
  }, [])

  useEffect(() => {
    if (!open || !canApps || q.length < 2) return
    const controller = new AbortController()
    backofficeApi.applications({ q, pageSize: 6 }, controller.signal).then(
      (r) => setResults({ q, items: r.items }),
      () => undefined,
    )
    return () => controller.abort()
  }, [open, q, canApps])

  const go = (href: string) => {
    setOpen(false)
    setQuery('')
    navigate(href)
  }
  const pages = NAV.flatMap((g) => g.items).filter((i) => has(i.permission))
  const apps = results && results.q === q ? results.items : []

  return (
    <>
      <Button variant="outline" size="sm" className="h-8 w-full justify-start gap-2 text-muted-foreground sm:w-64" onClick={() => setOpen(true)}>
        <MagnifyingGlassIcon aria-hidden="true" />
        <span className="flex-1 truncate text-start">{t('shell.search')}</span>
        <kbd className="pointer-events-none hidden rounded border bg-muted px-1.5 font-mono text-xs sm:inline-block" dir="ltr">
          {isMac ? '⌘K' : 'Ctrl K'}
        </kbd>
      </Button>
      <CommandDialog open={open} onOpenChange={setOpen} title={t('shell.search')} description={t('shell.commandPlaceholder')}>
        <CommandInput placeholder={t('shell.commandPlaceholder')} value={query} onValueChange={setQuery} />
        <CommandList>
          <CommandEmpty>{t('shell.noResults')}</CommandEmpty>
          {canApps && query.trim().length >= 2 && (
            <CommandGroup heading={t('nav.applications')}>
              {apps.map((a) => (
                <CommandItem key={a.id} value={`app ${a.id}`} keywords={[a.referenceNumber, query]} onSelect={() => go(`/applications/${a.id}`)}>
                  <FileTextIcon aria-hidden="true" />
                  <span dir="ltr">{a.referenceNumber}</span>
                  <span className="truncate text-muted-foreground">{l(a.serviceName)}</span>
                </CommandItem>
              ))}
              <CommandItem value="search applications" keywords={[query]} onSelect={() => go(`/applications?q=${encodeURIComponent(query.trim())}`)}>
                <MagnifyingGlassIcon aria-hidden="true" />
                {t('shell.findApplications', { q: query.trim() })}
              </CommandItem>
            </CommandGroup>
          )}
          <CommandGroup heading={t('shell.pages')}>
            {pages.map((p) => (
              <CommandItem key={p.href} value={`page ${t(p.labelKey)} ${p.href}`} onSelect={() => go(p.href)}>
                <p.icon aria-hidden="true" />
                {t(p.labelKey)}
                <CommandShortcut dir="ltr">{p.href}</CommandShortcut>
              </CommandItem>
            ))}
          </CommandGroup>
        </CommandList>
      </CommandDialog>
    </>
  )
}
