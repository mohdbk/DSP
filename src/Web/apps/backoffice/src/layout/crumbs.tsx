import { useState, type ReactNode } from 'react'
import { CrumbContext } from './crumbs-context'

/** Holds the label of the current record (application reference, service code) for the top-bar breadcrumbs. */
export function CrumbProvider({ children }: { children: ReactNode }) {
  const [label, setLabel] = useState<string>()
  return <CrumbContext.Provider value={{ label, setLabel }}>{children}</CrumbContext.Provider>
}
