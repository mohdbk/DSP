import { WarningOctagonIcon } from '@phosphor-icons/react'
import { Component, type ReactNode } from 'react'
import { useLocation } from 'react-router'
import { useLocale } from '@/shared'
import { Button } from '@/components/ui/button'
import { EmptyState, Page } from './Page'

class Boundary extends Component<{ children: ReactNode; fallback: (error: Error, reset: () => void) => ReactNode }, { error?: Error }> {
  state: { error?: Error } = {}
  static getDerivedStateFromError(error: Error) {
    return { error }
  }
  render() {
    return this.state.error ? this.props.fallback(this.state.error, () => this.setState({ error: undefined })) : this.props.children
  }
}

/** Keeps a page error inside the shell (sidebar and top bar stay usable); resets on navigation. */
export function RouteErrorBoundary({ children }: { children: ReactNode }) {
  const { pathname } = useLocation()
  const { t } = useLocale()
  return (
    <Boundary
      key={pathname}
      fallback={(error, reset) => (
        <Page>
          <h1 className="sr-only">{t('common.errorTitle')}</h1>
          <EmptyState icon={WarningOctagonIcon} title={t('common.errorTitle')} description={error.message} action={<Button variant="outline" onClick={reset}>{t('common.retry')}</Button>} />
        </Page>
      )}
    >
      {children}
    </Boundary>
  )
}
