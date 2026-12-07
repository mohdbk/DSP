import { useLocale } from '@/shared'
import { useState } from 'react'
import { Outlet } from 'react-router'
import { SidebarInset, SidebarProvider } from '@/components/ui/sidebar'
import { AppSidebar } from './AppSidebar'
import { initialSidebarOpen } from './sidebarState'
import { CrumbProvider } from './crumbs'
import { TopBar } from './TopBar'


/** Back-office shell: shadcn sidebar (inline-start), top bar with breadcrumbs and command palette. */
export function BackofficeLayout() {
  const { t } = useLocale()
  const [defaultOpen] = useState(initialSidebarOpen)
  return (
    <CrumbProvider>
      <SidebarProvider defaultOpen={defaultOpen}>
        <a href="#main-content" className="sr-only z-50 rounded-md bg-primary px-3 py-2 text-primary-foreground focus:not-sr-only focus:fixed focus:start-2 focus:top-2">
          {t('common.skipToContent')}
        </a>
        <AppSidebar />
        <SidebarInset id="main-content" tabIndex={-1} className="min-w-0 outline-none">
          <TopBar />
          <Outlet />
        </SidebarInset>
      </SidebarProvider>
    </CrumbProvider>
  )
}
