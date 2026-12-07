import type { ReactNode } from 'react'
import { useAegovRouterLinks } from '../routing/useAegovRouterLinks'
import { Toaster } from './Toaster'

/** App wiring that must sit inside the router: AEGOV links navigate client-side; toasts host. */
export function AppProviders({ children }: { children: ReactNode }) {
  useAegovRouterLinks()
  return <Toaster>{children}</Toaster>
}
