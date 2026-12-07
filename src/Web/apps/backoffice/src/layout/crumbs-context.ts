import { createContext, useContext, useEffect } from 'react'

export interface CrumbState {
  label?: string
  setLabel: (label: string | undefined) => void
}

export const CrumbContext = createContext<CrumbState>({ setLabel: () => undefined })

export function useCrumbState() {
  return useContext(CrumbContext)
}

/** Pages showing one record call this with its display label. */
export function useCrumbLabel(label: string | undefined) {
  const { setLabel } = useContext(CrumbContext)
  useEffect(() => {
    setLabel(label)
    return () => setLabel(undefined)
  }, [label, setLabel])
}
