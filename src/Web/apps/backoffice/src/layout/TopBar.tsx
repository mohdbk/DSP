import { useLocale } from '@/shared'
import { TranslateIcon } from '@phosphor-icons/react'
import { Fragment } from 'react'
import { Link, useLocation } from 'react-router'
import { Button } from '@/components/ui/button'
import { Breadcrumb, BreadcrumbItem, BreadcrumbLink, BreadcrumbList, BreadcrumbPage, BreadcrumbSeparator } from '@/components/ui/breadcrumb'
import { Separator } from '@/components/ui/separator'
import { SidebarTrigger } from '@/components/ui/sidebar'
import { CommandPalette } from './CommandPalette'
import { useCrumbState } from './crumbs-context'

interface Crumb {
  label: string
  href?: string
}

/** Breadcrumbs from the route; the last crumb of a record page comes from useCrumbLabel(). */
function useCrumbs(): Crumb[] {
  const { t } = useLocale()
  const { pathname, search } = useLocation()
  const { label } = useCrumbState()
  const params = new URLSearchParams(search)
  const parts = pathname.split('/').filter(Boolean)
  const root: Crumb = { label: t('nav.dashboard'), href: '/' }
  if (parts.length === 0) return [{ label: t('nav.dashboard') }]
  const [section, sub, record] = parts
  if (section === 'registry') {
    const subs: Record<string, string> = { entities: t('nav.registryEntities'), 'entity-types': t('nav.registryEntityTypes'), items: t('nav.records'), 'item-types': t('nav.registryItemTypes'), connectors: t('nav.registryLookupSources') }
    const registry: Crumb = { label: t('nav.registry'), href: '/registry/entities' }
    if (!sub || !subs[sub]) return [root, { label: registry.label }]
    if (!record) return [root, registry, { label: subs[sub] }]
    return [root, registry, { label: subs[sub], href: `/registry/${sub}` }, { label: label ?? '…' }]
  }
  const sections: Record<string, string> = {
    tasks: t('nav.tasks'),
    queues: t('nav.queues'),
    applications: t('nav.applications'),
    catalog: t('nav.catalog'),
    access: t('nav.access'),
    staff: t('nav.staff'),
    localization: t('nav.localization'),
    studio: t('nav.studio'),
    calendar: t('nav.workingCalendar'),
    connections: t('nav.connections'),
    'certificate-layouts': t('nav.certificateLayouts'),
    reference: t('nav.referenceData'),
    content: t('nav.content'),
    feedback: t('nav.pageFeedback'),
    audit: t('nav.auditLog'),
  }
  // An application opened from the task inbox leads back to the inbox, with its filters (?from=tasks&back=…).
  if (section === 'applications' && sub && params.get('from') === 'tasks') {
    const back = params.get('back') ?? ''
    return [root, { label: t('nav.tasks'), href: `/tasks${back.startsWith('?') ? back : ''}` }, { label: label ?? '…' }]
  }
  const top: Crumb = { label: sections[section] ?? t('common.notFound'), href: section === 'content' ? undefined : `/${section}` }
  if (!sub) return [root, { label: top.label }]
  const leaf = section === 'content' && sub === 'hero-slides' ? t('nav.heroSlides') : section === 'catalog' && sub === 'topics' ? t('nav.topics') : section === 'catalog' && sub === 'synonyms' ? t('nav.synonyms') : section === 'catalog' && sub === 'new' ? t('editor.titleNew') : (label ?? '…')
  return [root, top, { label: leaf }]
}

export function TopBar() {
  const { t } = useLocale()
  const crumbs = useCrumbs()
  return (
    <header className="sticky top-0 z-20 flex h-14 shrink-0 items-center gap-2 border-b bg-background/90 px-4 backdrop-blur supports-backdrop-filter:bg-background/70">
      <SidebarTrigger className="-ms-1" aria-label={t('shell.toggleSidebar')} />
      <Separator orientation="vertical" className="me-2 h-4 data-[orientation=vertical]:h-4" />
      <Breadcrumb className="hidden min-w-0 flex-1 md:block">
        <BreadcrumbList className="flex-nowrap">
          {crumbs.map((c, i) => (
            <Fragment key={i}>
              {i > 0 && <BreadcrumbSeparator />}
              <BreadcrumbItem className={i < crumbs.length - 1 ? 'shrink-0' : 'min-w-0'}>
                {c.href ? (
                  <BreadcrumbLink asChild>
                    <Link to={c.href}>{c.label}</Link>
                  </BreadcrumbLink>
                ) : (
                  <BreadcrumbPage className="truncate" dir="auto">
                    {c.label}
                  </BreadcrumbPage>
                )}
              </BreadcrumbItem>
            </Fragment>
          ))}
        </BreadcrumbList>
      </Breadcrumb>
      <div className="ms-auto flex flex-1 items-center justify-end gap-2 md:flex-none">
        <CommandPalette />
        <LanguageToggle />
      </div>
    </header>
  )
}

/** One click to the other language (bilingual staff switch often to check Arabic content). */
function LanguageToggle() {
  const { t, lang, languages, setLanguage } = useLocale()
  const others = languages.filter((x) => x.code !== lang)
  if (others.length === 0) return null
  const next = others[0]
  return (
    <Button variant="ghost" size="sm" className="h-8 gap-1.5" title={t('shell.language')} onClick={() => setLanguage(next.code)}>
      <TranslateIcon aria-hidden="true" />
      <span lang={next.code} dir={next.dir}>
        {next.nativeName}
      </span>
    </Button>
  )
}
