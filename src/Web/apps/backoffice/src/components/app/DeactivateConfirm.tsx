import { processUsagesApi, useAsync, useLocale } from '@/shared'
import { FlowArrowIcon, WarningIcon } from '@phosphor-icons/react'
import { Link } from 'react-router'
import { AlertDialog, AlertDialogAction, AlertDialogCancel, AlertDialogContent, AlertDialogDescription, AlertDialogFooter, AlertDialogHeader, AlertDialogTitle } from '@/components/ui/alert-dialog'
import { buttonVariants } from '@/components/ui/button-variants'
import { Spinner } from './Spinner'

export interface ExtraUsage {
  key: string
  label: string
  href?: string
}

/**
 * Confirms switching off a connection or certificate layout and names what depends on it: the processes that use it
 * (from the server) and any extra users the page knows (e.g. record types that issue a layout).
 */
export function DeactivateConfirm({
  target,
  by,
  extra = [],
  busy,
  onConfirm,
  onCancel,
}: {
  /** What is being deactivated; null closes the dialog. */
  target: { code: string; name: string } | null
  by: 'connector' | 'certificateTemplate'
  extra?: ExtraUsage[]
  busy?: boolean
  onConfirm: () => void
  onCancel: () => void
}) {
  const { t, l } = useLocale()
  const usages = useAsync(
    (signal) => (target ? processUsagesApi.find(by === 'connector' ? { connector: target.code } : { certificateTemplate: target.code }, signal) : Promise.resolve([])),
    `usages:${by}:${target?.code ?? '-'}`,
  )
  const processes = (usages.data ?? []).filter((p) => p.isActive)
  const affected = processes.length + extra.length
  return (
    <AlertDialog open={!!target} onOpenChange={(o) => !o && !busy && onCancel()}>
      <AlertDialogContent>
        <AlertDialogHeader>
          <AlertDialogTitle>{t('deactivate.title', { name: target?.name ?? '' })}</AlertDialogTitle>
          <AlertDialogDescription>{t(by === 'connector' ? 'deactivate.connectorLead' : 'deactivate.layoutLead')}</AlertDialogDescription>
        </AlertDialogHeader>
        {usages.loading ? (
          <div className="flex items-center gap-2 text-sm text-muted-foreground">
            <Spinner /> {t('deactivate.checking')}
          </div>
        ) : affected === 0 ? (
          <p className="text-sm text-muted-foreground">{t('deactivate.unused')}</p>
        ) : (
          <div className="space-y-2 rounded-lg border border-destructive/30 bg-destructive/5 p-3">
            <p className="flex items-center gap-2 text-sm font-medium">
              <WarningIcon className="size-4 text-destructive" aria-hidden="true" />
              {t('deactivate.usedBy', { count: affected })}
            </p>
            <ul className="ms-6 list-disc space-y-1 text-sm">
              {processes.map((p) => (
                <li key={p.processId}>
                  <Link to={`/studio/${p.processId}`} className="underline-offset-4 hover:underline">
                    <FlowArrowIcon className="me-1 inline size-3.5 align-text-bottom" aria-hidden="true" />
                    {l(p.name) || p.processId}
                  </Link>
                </li>
              ))}
              {extra.map((x) => (
                <li key={x.key}>
                  {x.href ? (
                    <Link to={x.href} className="underline-offset-4 hover:underline">
                      {x.label}
                    </Link>
                  ) : (
                    x.label
                  )}
                </li>
              ))}
            </ul>
          </div>
        )}
        <AlertDialogFooter>
          <AlertDialogCancel disabled={busy}>{t('common.cancel')}</AlertDialogCancel>
          <AlertDialogAction
            className={buttonVariants({ variant: 'destructive' })}
            disabled={busy || usages.loading}
            onClick={(e) => {
              e.preventDefault()
              onConfirm()
            }}
          >
            {busy && <Spinner />}
            {t('deactivate.confirm')}
          </AlertDialogAction>
        </AlertDialogFooter>
      </AlertDialogContent>
    </AlertDialog>
  )
}
