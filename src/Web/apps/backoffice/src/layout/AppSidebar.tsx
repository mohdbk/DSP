import { useLocale } from '@/shared'
import { Link, useLocation } from 'react-router'
import { useAccess } from '@/access/useAccess'
import { Sidebar, SidebarContent, SidebarFooter, SidebarGroup, SidebarGroupContent, SidebarGroupLabel, SidebarHeader, SidebarMenu, SidebarMenuButton, SidebarMenuItem, SidebarRail } from '@/components/ui/sidebar'
import { useSidebar } from '@/components/ui/sidebar-context'
import { BrandMark } from './BrandMark'
import { NAV, isActive } from './nav'
import { UserMenu } from './UserMenu'

/** Collapsible shell navigation on the inline-start side (icons + labels; icons only when collapsed). */
export function AppSidebar() {
  const { t } = useLocale()
  const { has } = useAccess()
  const { pathname } = useLocation()
  const { state, isMobile, setOpenMobile } = useSidebar()
  const collapsed = state === 'collapsed' && !isMobile

  return (
    <Sidebar side="left" collapsible="icon" aria-label={t('nav.main')}>
      <SidebarHeader className="border-b border-sidebar-border">
        <Link to="/" className="flex min-h-12 items-center gap-2 overflow-hidden rounded-md px-1 py-1 outline-none focus-visible:ring-2 focus-visible:ring-sidebar-ring" onClick={() => setOpenMobile(false)}>
          {collapsed ? (
            <span className="flex size-8 shrink-0 items-center justify-center rounded-lg bg-sidebar-primary text-xs leading-none font-bold tracking-tighter text-sidebar-primary-foreground" role="img" aria-label={t('entity.logoAlt')}>
              {t('app.monogram')}
            </span>
          ) : (
            <span className="flex flex-col gap-1">
              <BrandMark className="h-12" />
              <span className="text-xs font-medium text-muted-foreground">{t('app.brandSub')}</span>
            </span>
          )}
        </Link>
      </SidebarHeader>
      <SidebarContent>
        {NAV.map((group) => {
          const items = group.items.filter((i) => has(i.permission))
          if (items.length === 0) return null
          return (
            <SidebarGroup key={group.labelKey}>
              <SidebarGroupLabel>{t(group.labelKey)}</SidebarGroupLabel>
              <SidebarGroupContent>
                <SidebarMenu>
                  {items.map((item) => {
                    const active = isActive(item, pathname)
                    const label = t(item.labelKey)
                    return (
                      <SidebarMenuItem key={item.href}>
                        <SidebarMenuButton asChild isActive={active} tooltip={label}>
                          <Link to={item.href} aria-current={active ? 'page' : undefined} onClick={() => setOpenMobile(false)}>
                            <item.icon weight={active ? 'fill' : 'regular'} aria-hidden="true" />
                            <span>{label}</span>
                          </Link>
                        </SidebarMenuButton>
                      </SidebarMenuItem>
                    )
                  })}
                </SidebarMenu>
              </SidebarGroupContent>
            </SidebarGroup>
          )
        })}
      </SidebarContent>
      <SidebarFooter className="border-t border-sidebar-border">
        <UserMenu />
      </SidebarFooter>
      <SidebarRail />
    </Sidebar>
  )
}
