import { ChatCircleTextIcon, ClockCounterClockwiseIcon, MagnifyingGlassPlusIcon, ListBulletsIcon, BuildingsIcon, CalendarDotsIcon, CertificateIcon, ChartPieSliceIcon, FilmSlateIcon, FilesIcon, FlowArrowIcon, SquaresFourIcon, StackIcon, TrayIcon, TreeStructureIcon, TranslateIcon, ShieldCheckIcon, IdentificationCardIcon, TagIcon, PlugsConnectedIcon, PlugIcon, SealCheckIcon, UsersThreeIcon, type Icon } from '@phosphor-icons/react'
import { P } from '@/access/permissions'

export interface NavItem {
  href: string
  labelKey: string
  icon: Icon
  permission: string
  /** Active when the path equals href (true) or starts with it (false). */
  exact?: boolean
}

export interface NavGroup {
  labelKey: string
  items: NavItem[]
}

/** Shell navigation, filtered by GET /api/access/me permissions. */
export const NAV: NavGroup[] = [
  {
    labelKey: 'nav.groupWork',
    items: [
      { href: '/', labelKey: 'nav.dashboard', icon: ChartPieSliceIcon, permission: P.dashboardView, exact: true },
      { href: '/tasks', labelKey: 'nav.tasks', icon: TrayIcon, permission: P.tasksView },
      { href: '/applications', labelKey: 'nav.applications', icon: FilesIcon, permission: P.applicationsView },
    ],
  },
  {
    labelKey: 'nav.groupRegistry',
    items: [
      { href: '/registry/entities', labelKey: 'nav.registryEntities', icon: BuildingsIcon, permission: P.registryView },
      { href: '/registry/entity-types', labelKey: 'nav.registryEntityTypes', icon: TreeStructureIcon, permission: P.registryView },
      { href: '/registry/items', labelKey: 'nav.records', icon: CertificateIcon, permission: P.registryView },
      { href: '/registry/item-types', labelKey: 'nav.registryItemTypes', icon: StackIcon, permission: P.registryView },
      { href: '/registry/connectors', labelKey: 'nav.registryLookupSources', icon: PlugsConnectedIcon, permission: P.registryView },
    ],
  },
  {
    labelKey: 'nav.groupCatalogue',
    items: [
      { href: '/catalog', labelKey: 'nav.services', icon: SquaresFourIcon, permission: P.catalogView, exact: true },
      { href: '/catalog/topics', labelKey: 'nav.topics', icon: TagIcon, permission: P.catalogView },
      { href: '/catalog/synonyms', labelKey: 'nav.synonyms', icon: MagnifyingGlassPlusIcon, permission: P.catalogView },
    ],
  },
  {
    labelKey: 'nav.groupContent',
    items: [{ href: '/content/hero-slides', labelKey: 'nav.heroSlides', icon: FilmSlateIcon, permission: P.contentView }],
  },
  {
    labelKey: 'nav.groupAdmin',
    items: [
      { href: '/localization', labelKey: 'nav.localization', icon: TranslateIcon, permission: P.localizationView },
      { href: '/access', labelKey: 'nav.access', icon: ShieldCheckIcon, permission: P.accessView },
      { href: '/staff', labelKey: 'nav.staff', icon: IdentificationCardIcon, permission: P.accessView },
      { href: '/audit', labelKey: 'nav.auditLog', icon: ClockCounterClockwiseIcon, permission: P.auditView },
      { href: '/studio', labelKey: 'nav.studio', icon: FlowArrowIcon, permission: P.workflowsView },
      { href: '/queues', labelKey: 'nav.queues', icon: UsersThreeIcon, permission: P.tasksView },
      { href: '/calendar', labelKey: 'nav.workingCalendar', icon: CalendarDotsIcon, permission: P.workflowsView },
      { href: '/connections', labelKey: 'nav.connections', icon: PlugIcon, permission: P.workflowsView },
      { href: '/certificate-layouts', labelKey: 'nav.certificateLayouts', icon: SealCheckIcon, permission: P.documentsView },
      { href: '/reference', labelKey: 'nav.referenceData', icon: ListBulletsIcon, permission: P.referenceManage },
      { href: '/feedback', labelKey: 'nav.pageFeedback', icon: ChatCircleTextIcon, permission: P.contentView },
    ],
  },
]

export function isActive(item: NavItem, pathname: string): boolean {
  if (item.exact) {
    // the service editor (/catalog/:id) belongs to "Services", not to "Topics"
    if (item.href === '/catalog') return pathname === '/catalog' || (pathname.startsWith('/catalog/') && !pathname.startsWith('/catalog/topics'))
    return pathname === item.href
  }
  return pathname === item.href || pathname.startsWith(`${item.href}/`)
}
