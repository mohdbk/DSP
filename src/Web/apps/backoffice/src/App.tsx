import { useLocale } from '@/shared'
import { lazy, Suspense, type ReactNode } from 'react'
import { Navigate, Outlet as RoutedOutlet, Route, Routes } from 'react-router'
import { Direction } from 'radix-ui'
import { AccessProvider, RequirePermission } from './access/AccessContext'
import { P } from './access/permissions'
import { useAccess } from './access/useAccess'
import { AuthCallback, DevSignIn, RequireAuth } from './auth/AuthPages'
import { CardsSkeleton, DetailSkeleton, ListSkeleton, Page } from './components/app/Page'
import { RouteErrorBoundary } from './components/app/RouteErrorBoundary'
import { Toaster } from './components/ui/sonner'
import { TooltipProvider } from './components/ui/tooltip'
import { DEV_TOKEN_KEY, backofficePersonas } from './devPersonas'
import { BackofficeLayout } from './layout/BackofficeLayout'

const Dashboard = lazy(() => import('./pages/Dashboard'))
const TaskInbox = lazy(() => import('./pages/tasks/TaskInbox'))
const QueuesPage = lazy(() => import('./pages/queues/QueuesPage'))
const ApplicationsSearch = lazy(() => import('./pages/applications/ApplicationsSearch'))
const ApplicationReview = lazy(() => import('./pages/applications/ApplicationReview'))
const CatalogList = lazy(() => import('./pages/catalog/CatalogList'))
const ServiceEditor = lazy(() => import('./pages/catalog/editor/ServiceEditor'))
const Topics = lazy(() => import('./pages/catalog/Topics'))
const AccessAdmin = lazy(() => import('./pages/access/AccessAdmin'))
const AuditLog = lazy(() => import('./pages/audit/AuditLog'))
const StaffDirectory = lazy(() => import('./pages/access/StaffDirectory'))
const StudioList = lazy(() => import('./pages/studio/StudioList'))
const ProcessDesigner = lazy(() => import('./pages/studio/ProcessDesigner'))
const WorkingCalendarPage = lazy(() => import('./pages/calendar/WorkingCalendarPage'))
const ConnectionsPage = lazy(() => import('./pages/connections/ConnectionsPage'))
const CertificateLayoutsPage = lazy(() => import('./pages/certificates/CertificateLayoutsPage'))
const ReferenceLists = lazy(() => import('./pages/reference/ReferenceLists'))
const ReferenceListDetail = lazy(() => import('./pages/reference/ReferenceListDetail'))
const LocalizationAdmin = lazy(() => import('./pages/localization/LocalizationAdmin'))
const HeroSlides = lazy(() => import('./pages/content/HeroSlides'))
const EntitiesList = lazy(() => import('./pages/registry/EntitiesList'))
const EntityDetail = lazy(() => import('./pages/registry/EntityDetail'))
const EntityTypes = lazy(() => import('./pages/registry/EntityTypes'))
const ItemsList = lazy(() => import('./pages/registry/ItemsList'))
const ItemDetail = lazy(() => import('./pages/registry/ItemDetail'))
const ItemTypes = lazy(() => import('./pages/registry/ItemTypes'))
const Connectors = lazy(() => import('./pages/registry/Connectors'))
const Synonyms = lazy(() => import('./pages/catalog/Synonyms'))
const PageFeedback = lazy(() => import('./pages/feedback/PageFeedback'))
const NotFound = lazy(() => import('./pages/NotFound'))

const guard = (anyOf: string[], page: ReactNode) => <RequirePermission anyOf={anyOf}>{page}</RequirePermission>

/** Landing page: the dashboard, or the first area the user can use. */
function Home() {
  const { has } = useAccess()
  if (has(P.dashboardView)) return <Dashboard />
  if (has(P.tasksView)) return <Navigate to="/tasks" replace />
  if (has(P.applicationsView)) return <Navigate to="/applications" replace />
  if (has(P.catalogView)) return <Navigate to="/catalog" replace />
  if (has(P.registryView)) return <Navigate to="/registry/entities" replace />
  if (has(P.accessView)) return <Navigate to="/access" replace />
  if (has(P.auditView)) return <Navigate to="/audit" replace />
  if (has(P.localizationView)) return <Navigate to="/localization" replace />
  if (has(P.contentView)) return <Navigate to="/content/hero-slides" replace />
  return guard([P.dashboardView], null)
}

function Shell() {
  return (
    <RequireAuth>
      <AccessProvider>
        <BackofficeLayout />
      </AccessProvider>
    </RequireAuth>
  )
}

type Shape = 'cards' | 'list' | 'detail'

/** Loading fallback in the shape of the page that is loading, so a table page never flashes dashboard cards. */
const PageFallback = ({ shape = 'cards' }: { shape?: Shape }) => (
  <Page>{shape === 'list' ? <ListSkeleton /> : shape === 'detail' ? <DetailSkeleton /> : <CardsSkeleton />}</Page>
)

const shaped = (shape: Shape, page: ReactNode) => <Suspense fallback={<PageFallback shape={shape} />}>{page}</Suspense>
const list = (anyOf: string[], page: ReactNode) => guard(anyOf, shaped('list', page))
const detail = (anyOf: string[], page: ReactNode) => guard(anyOf, shaped('detail', page))

export default function App() {
  const { dir } = useLocale()
  return (
    <Direction.Provider dir={dir}>
      <TooltipProvider delayDuration={300}>
        <Routes>
          <Route path="auth/callback" element={<AuthCallback />} />
          <Route path="dev/sign-in" element={<DevSignIn personas={backofficePersonas} storageKey={DEV_TOKEN_KEY} />} />
          <Route element={<Shell />}>
            <Route
              element={
                <RouteErrorBoundary>
                  <Suspense fallback={<PageFallback />}>
                    <RoutedOutlet />
                  </Suspense>
                </RouteErrorBoundary>
              }
            >
              <Route index element={<Home />} />
              <Route path="tasks" element={list([P.tasksView], <TaskInbox />)} />
              <Route path="queues" element={list([P.tasksView], <QueuesPage />)} />
              <Route path="applications" element={list([P.applicationsView], <ApplicationsSearch />)} />
              <Route path="applications/:id" element={detail([P.applicationsView], <ApplicationReview />)} />
              <Route path="catalog" element={list([P.catalogView], <CatalogList />)} />
              <Route path="catalog/topics" element={list([P.catalogView], <Topics />)} />
              <Route path="catalog/synonyms" element={list([P.catalogView], <Synonyms />)} />
              <Route path="feedback" element={list([P.contentView], <PageFeedback />)} />
              <Route path="catalog/new" element={detail([P.catalogEdit], <ServiceEditor />)} />
              <Route path="catalog/:id" element={detail([P.catalogView], <ServiceEditor />)} />
              <Route path="access" element={list([P.accessView], <AccessAdmin />)} />
              <Route path="audit" element={list([P.auditView], <AuditLog />)} />
              <Route path="staff" element={list([P.accessView], <StaffDirectory />)} />
              <Route path="localization" element={list([P.localizationView], <LocalizationAdmin />)} />
              <Route path="content/hero-slides" element={list([P.contentView], <HeroSlides />)} />
              <Route path="content" element={<Navigate to="/content/hero-slides" replace />} />
              <Route path="registry" element={<Navigate to="/registry/entities" replace />} />
              <Route path="registry/entities" element={list([P.registryView], <EntitiesList />)} />
              <Route path="registry/entities/:id" element={detail([P.registryView], <EntityDetail />)} />
              <Route path="registry/entity-types" element={list([P.registryView], <EntityTypes />)} />
              <Route path="registry/organizations" element={<Navigate to="/registry/entities" replace />} />
              <Route path="registry/items" element={list([P.registryView], <ItemsList />)} />
              <Route path="registry/items/:id" element={detail([P.registryView], <ItemDetail />)} />
              <Route path="registry/item-types" element={list([P.registryView], <ItemTypes />)} />
              <Route path="registry/connectors" element={list([P.registryView], <Connectors />)} />
              <Route path="studio" element={list([P.workflowsView], <StudioList />)} />
              <Route path="studio/:id" element={detail([P.workflowsView], <ProcessDesigner />)} />
              <Route path="calendar" element={detail([P.workflowsView], <WorkingCalendarPage />)} />
              <Route path="connections" element={list([P.workflowsView], <ConnectionsPage />)} />
              <Route path="certificate-layouts" element={list([P.documentsView], <CertificateLayoutsPage />)} />
              <Route path="reference" element={list([P.referenceManage], <ReferenceLists />)} />
              <Route path="reference/:code" element={detail([P.referenceManage], <ReferenceListDetail />)} />
              <Route path="*" element={<NotFound />} />
            </Route>
          </Route>
        </Routes>
        <Toaster />
      </TooltipProvider>
    </Direction.Provider>
  )
}
