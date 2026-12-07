import { WarningCircleIcon } from '@phosphor-icons/react'
import { Component, type ReactNode } from 'react'
import { Alert, AlertDescription } from '@/components/ui/alert'

/** Keeps a broken schema from crashing the editor. */
export class PreviewBoundary extends Component<{ children: ReactNode }, { error?: Error }> {
  state: { error?: Error } = {}
  static getDerivedStateFromError(error: Error) {
    return { error }
  }
  render() {
    return this.state.error ? (
      <Alert variant="destructive">
        <WarningCircleIcon aria-hidden="true" />
        <AlertDescription>{this.state.error.message}</AlertDescription>
      </Alert>
    ) : (
      this.props.children
    )
  }
}
