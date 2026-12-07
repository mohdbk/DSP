import { useLocale } from '@/shared'
import { ArrowClockwiseIcon, CloudWarningIcon, SignOutIcon } from '@phosphor-icons/react'
import { useState } from 'react'
import { useSignOut } from '@/access/useSignOut'
import { CardsSkeleton, EmptyState, Page } from '@/components/app/Page'
import { problemText } from '@/components/app/problem'
import { Button } from '@/components/ui/button'
import { Separator } from '@/components/ui/separator'
import { Sidebar, SidebarContent, SidebarFooter, SidebarGroup, SidebarHeader, SidebarInset, SidebarMenu, SidebarMenuItem, SidebarMenuSkeleton, SidebarProvider, SidebarTrigger } from '@/components/ui/sidebar'
import { Skeleton } from '@/components/ui/skeleton'
import { BrandMark } from './BrandMark'
import { initialSidebarOpen } from './sidebarState'

const GROUPS = [3, 2, 1, 3]

/**
 * The real shell (sidebar with the logo, top bar) while GET /api/access/me loads for the first time: skeleton nav
 * and page instead of a text screen; screen readers hear one polite status message. With `error`, a calm error
 * state with Retry and Sign out replaces the page skeleton.
 */
export function ShellFallback({ error, onRetry }: { error?: unknown; onRetry?: () => void }) {
  const { t } = useLocale()
  const signOut = useSignOut()
  const [defaultOpen] = useState(initialSidebarOpen)
  return (
    <SidebarProvider defaultOpen={defaultOpen}>
      <Sidebar side="left" collapsible="icon" aria-label={t('nav.main')}>
        <SidebarHeader className="border-b border-sidebar-border">
          <div className="flex min-h-12 items-center overflow-hidden px-1 py-1 group-data-[collapsible=icon]:justify-center">
            <span className="flex flex-col gap-1 group-data-[collapsible=icon]:hidden">
              <BrandMark className="h-12" />
              <span className="text-xs font-medium text-muted-foreground">{t('app.brandSub')}</span>
            </span>
            <Skeleton className="hidden size-8 rounded-lg group-data-[collapsible=icon]:block" />
          </div>
        </SidebarHeader>
        <SidebarContent aria-hidden="true">
          {GROUPS.map((count, g) => (
            <SidebarGroup key={g}>
              <Skeleton className="mx-2 mb-2 h-3 w-16 group-data-[collapsible=icon]:hidden" />
              <SidebarMenu>
                {Array.from({ length: count }, (_, i) => (
                  <SidebarMenuItem key={i}>
                    <SidebarMenuSkeleton showIcon />
                  </SidebarMenuItem>
                ))}
              </SidebarMenu>
            </SidebarGroup>
          ))}
        </SidebarContent>
        <SidebarFooter className="border-t border-sidebar-border" aria-hidden="true">
          <div className="flex items-center gap-2 p-2">
            <Skeleton className="size-8 shrink-0 rounded-lg" />
            <div className="flex-1 space-y-1.5 group-data-[collapsible=icon]:hidden">
              <Skeleton className="h-3 w-28" />
              <Skeleton className="h-2.5 w-20" />
            </div>
          </div>
        </SidebarFooter>
      </Sidebar>
      <SidebarInset id="main-content" tabIndex={-1} className="min-w-0 outline-none">
        <header className="sticky top-0 z-20 flex h-14 shrink-0 items-center gap-2 border-b bg-background/90 px-4 backdrop-blur">
          <SidebarTrigger className="-ms-1" aria-label={t('shell.toggleSidebar')} />
          <Separator orientation="vertical" className="me-2 h-4 data-[orientation=vertical]:h-4" />
          <Skeleton className="hidden h-4 w-40 md:block" aria-hidden="true" />
          <Skeleton className="ms-auto h-9 w-56" aria-hidden="true" />
        </header>
        {error ? (
          <Page>
            <h1 className="sr-only">{t('access.loadFailed')}</h1>
            <EmptyState
              icon={CloudWarningIcon}
              title={t('access.loadFailed')}
              description={
                <>
                  {t('access.loadFailedText')}
                  <span className="mt-1 block text-xs">{problemText(error, t('common.errorTitle'))}</span>
                </>
              }
              className="py-16"
              action={
                <div className="flex flex-wrap justify-center gap-2">
                  <Button onClick={onRetry}>
                    <ArrowClockwiseIcon aria-hidden="true" />
                    {t('common.retry')}
                  </Button>
                  <Button variant="outline" onClick={signOut}>
                    <SignOutIcon className="rtl:-scale-x-100" aria-hidden="true" />
                    {t('auth.logout')}
                  </Button>
                </div>
              }
            />
          </Page>
        ) : (
          <Page>
            <p role="status" aria-live="polite" className="sr-only">
              {t('access.preparing')}
            </p>
            <div className="space-y-2" aria-hidden="true">
              <Skeleton className="h-8 w-64" />
              <Skeleton className="h-4 w-96 max-w-full" />
            </div>
            <div aria-hidden="true" className="contents">
              <CardsSkeleton />
              <Skeleton className="h-72 w-full rounded-xl" />
            </div>
          </Page>
        )}
      </SidebarInset>
    </SidebarProvider>
  )
}
