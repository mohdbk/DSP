import { AuthCallback, DevSignInPage, RequireAuth, useAuthMode } from '@dsp/shared'
import { LoadingState } from '@dsp/ui'
import { lazy, Suspense, type ReactNode } from 'react'
import { Navigate, Route, Routes, useParams } from 'react-router'
import { PortalLayout } from './components/PortalLayout'
import { DEV_TOKEN_KEY, portalPersonas } from './devPersonas'
import Home from './pages/Home'

const Catalogue = lazy(() => import('./pages/Catalogue'))
const ServiceDetail = lazy(() => import('./pages/ServiceDetail'))
const Apply = lazy(() => import('./pages/Apply'))
const MyApplications = lazy(() => import('./pages/MyApplications'))
const ApplicationDetail = lazy(() => import('./pages/ApplicationDetail'))
const CorrectApplication = lazy(() => import('./pages/CorrectApplication'))
const Notifications = lazy(() => import('./pages/Notifications'))
const MyEntities = lazy(() => import('./pages/MyEntities'))
const EntityDetail = lazy(() => import('./pages/EntityDetail'))
const RegisterEntityPage = lazy(() => import('./pages/RegisterEntityPage'))
const MyLicences = lazy(() => import('./pages/MyLicences'))
const LicenceDetail = lazy(() => import('./pages/LicenceDetail'))
const MyCertificates = lazy(() => import('./pages/MyCertificates'))
const VerifyCertificate = lazy(() => import('./pages/VerifyCertificate'))
const FormDemo = lazy(() => import('./pages/FormDemo'))
const NotFound = lazy(() => import('./pages/NotFound'))
const Legal = lazy(() => import('./pages/Legal'))
const SignIn = lazy(() => import('./pages/SignIn'))

const authed = (page: ReactNode) => <RequireAuth>{page}</RequireAuth>

function OrganizationRedirect() {
  const { id = '' } = useParams()
  return <Navigate to={`/entities/${id}`} replace />
}

export default function App() {
  const authMode = useAuthMode()
  return (
    <Suspense fallback={<LoadingState />}>
      <Routes>
        <Route element={<PortalLayout />}>
          <Route index element={<Home />} />
          <Route path="services" element={<Catalogue />} />
          <Route path="services/:slug" element={<ServiceDetail />} />
          <Route path="services/:slug/apply" element={authed(<Apply />)} />
          <Route path="applications" element={authed(<MyApplications />)} />
          <Route path="applications/:id" element={authed(<ApplicationDetail />)} />
          <Route path="applications/:id/correct" element={authed(<CorrectApplication />)} />
          <Route path="notifications" element={authed(<Notifications />)} />
          <Route path="entities" element={authed(<MyEntities />)} />
          <Route path="entities/register/:typeCode" element={authed(<RegisterEntityPage />)} />
          <Route path="entities/:id" element={authed(<EntityDetail />)} />
          {/* Old links: organisations are now entities. */}
          <Route path="organizations" element={<Navigate to="/entities" replace />} />
          <Route path="organizations/:id" element={<OrganizationRedirect />} />
          <Route path="licences" element={authed(<MyLicences />)} />
          <Route path="licences/:id" element={authed(<LicenceDetail />)} />
          <Route path="certificates" element={authed(<MyCertificates />)} />
          {/* Public: opened from the QR code printed on a certificate. */}
          <Route path="verify" element={<VerifyCertificate />} />
          <Route path="verify/:code" element={<VerifyCertificate />} />
          {/* Development only: never routed in production builds. */}
          {authMode === 'dev' && <Route path="dev/form-demo" element={<FormDemo />} />}
          <Route path="accessibility" element={<Legal kind="accessibility" />} />
          <Route path="privacy" element={<Legal kind="privacy" />} />
          <Route path="terms" element={<Legal kind="terms" />} />
          <Route path="sitemap" element={<Legal kind="sitemap" />} />
          <Route path="sign-in" element={<SignIn />} />
          <Route path="auth/callback" element={<AuthCallback />} />
          <Route path="dev/sign-in" element={<DevSignInPage personas={portalPersonas} storageKey={DEV_TOKEN_KEY} />} />
          <Route path="*" element={<NotFound />} />
        </Route>
      </Routes>
    </Suspense>
  )
}
