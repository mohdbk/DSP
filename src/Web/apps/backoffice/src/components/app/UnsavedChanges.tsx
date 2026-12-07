import { useLocale } from '@/shared'
import { useEffect } from 'react'
import { useBlocker } from 'react-router'
import { AlertDialog, AlertDialogAction, AlertDialogCancel, AlertDialogContent, AlertDialogDescription, AlertDialogFooter, AlertDialogHeader, AlertDialogTitle } from '@/components/ui/alert-dialog'
import { buttonVariants } from '@/components/ui/button-variants'

/**
 * Guards an editor with unsaved changes: in-app navigation asks first (stay, or leave and lose the changes), and the
 * browser warns on reload or closing the tab. Render it anywhere inside the editor.
 */
export function UnsavedChangesGuard({ dirty }: { dirty: boolean }) {
  const { t } = useLocale()
  const blocker = useBlocker(({ currentLocation, nextLocation }) => dirty && currentLocation.pathname !== nextLocation.pathname)
  useEffect(() => {
    if (!dirty) return
    const warn = (e: BeforeUnloadEvent) => e.preventDefault()
    window.addEventListener('beforeunload', warn)
    return () => window.removeEventListener('beforeunload', warn)
  }, [dirty])
  return (
    <AlertDialog open={blocker.state === 'blocked'} onOpenChange={(o) => !o && blocker.state === 'blocked' && blocker.reset()}>
      <AlertDialogContent>
        <AlertDialogHeader>
          <AlertDialogTitle>{t('unsaved.title')}</AlertDialogTitle>
          <AlertDialogDescription>{t('unsaved.body')}</AlertDialogDescription>
        </AlertDialogHeader>
        <AlertDialogFooter>
          <AlertDialogCancel onClick={() => blocker.state === 'blocked' && blocker.reset()}>{t('unsaved.stay')}</AlertDialogCancel>
          <AlertDialogAction className={buttonVariants({ variant: 'destructive' })} onClick={() => blocker.state === 'blocked' && blocker.proceed()}>
            {t('unsaved.leave')}
          </AlertDialogAction>
        </AlertDialogFooter>
      </AlertDialogContent>
    </AlertDialog>
  )
}

/** "Unsaved changes" marker next to an editor's Save button. */
export function DirtyIndicator({ dirty }: { dirty: boolean }) {
  const { t } = useLocale()
  if (!dirty) return null
  return (
    <span className="inline-flex items-center gap-1.5 text-xs text-muted-foreground" role="status">
      <span className="size-2 rounded-full bg-primary" aria-hidden="true" />
      {t('unsaved.marker')}
    </span>
  )
}
