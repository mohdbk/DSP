import { tasksApi, useLocale, type BulkTaskAction, type BulkTaskResult, type HumanTask } from '@/shared'
import { ArrowUUpLeftIcon, UserSwitchIcon, XIcon } from '@phosphor-icons/react'
import { useState } from 'react'
import { toast } from 'sonner'
import { TextInput } from '@/components/fields'
import { problemText } from '@/components/app/problem'
import { Spinner } from '@/components/app/Spinner'
import { Alert, AlertDescription, AlertTitle } from '@/components/ui/alert'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'

/** Supervisor bulk actions on the selected tasks: assign to an officer, or release back to their queues. */
export function BulkTaskBar({
  tasks,
  selected,
  onClear,
  onDone,
}: {
  tasks: HumanTask[]
  selected: ReadonlySet<string>
  onClear: () => void
  onDone: () => void
}) {
  const { t, formatNumber } = useLocale()
  const [assignOpen, setAssignOpen] = useState(false)
  const [userId, setUserId] = useState('')
  const [userName, setUserName] = useState('')
  const [busy, setBusy] = useState<BulkTaskAction>()
  const [failures, setFailures] = useState<{ ref: string; error: string }[]>([])

  const ids = [...selected]
  // Only claimed tasks can be released; open and claimed ones can be assigned.
  const chosen = tasks.filter((x) => selected.has(x.id))
  const releasable = chosen.filter((x) => x.status === 'Claimed').length
  const assignable = chosen.filter((x) => x.status === 'Open' || x.status === 'Claimed').length
  const refOf = (id: string) => {
    const task = tasks.find((x) => x.id === id)
    return task?.referenceNumber || id
  }

  const run = async (action: BulkTaskAction) => {
    setBusy(action)
    setFailures([])
    try {
      const targets = action === 'Release' ? chosen.filter((x) => x.status === 'Claimed').map((x) => x.id) : ids
      const results: BulkTaskResult[] = await tasksApi.bulk(action, targets, action === 'Assign' ? userId.trim() : undefined, action === 'Assign' ? userName.trim() : undefined)
      const failed = results.filter((r) => !r.succeeded)
      const ok = results.length - failed.length
      if (ok > 0) toast.success(t(action === 'Assign' ? 'tasksBulk.assignedToast' : 'tasksBulk.releasedToast', { count: ok, n: formatNumber(ok) }))
      setFailures(failed.map((f) => ({ ref: refOf(f.id), error: f.error || t('common.errorTitle') })))
      setAssignOpen(false)
      if (failed.length === 0) onClear()
      onDone()
    } catch (err) {
      toast.error(problemText(err, t('common.errorTitle')))
    } finally {
      setBusy(undefined)
    }
  }

  return (
    <div className="flex flex-col gap-3">
      {selected.size > 0 && (
        <div role="region" aria-label={t('tasksBulk.region')} className="sticky top-16 z-20 flex flex-wrap items-center gap-2 rounded-lg border border-primary/30 bg-brand-soft px-3 py-2 shadow-sm">
          <span className="text-sm font-medium" aria-live="polite">
            {t('tasksBulk.selected', { count: selected.size, n: formatNumber(selected.size) })}
          </span>
          <div className="ms-auto flex flex-wrap items-center gap-2">
            <Button size="sm" onClick={() => setAssignOpen(true)} disabled={!!busy || assignable === 0}>
              <UserSwitchIcon aria-hidden="true" />
              {t('tasksBulk.assign')}
            </Button>
            <Button size="sm" variant="outline" onClick={() => void run('Release')} disabled={!!busy || releasable === 0} title={releasable === 0 ? t('inbox.releaseNone') : undefined}>
              {busy === 'Release' ? <Spinner /> : <ArrowUUpLeftIcon className="rtl:-scale-x-100" aria-hidden="true" />}
              {t('inbox.releaseN', { n: formatNumber(releasable), total: formatNumber(chosen.length) })}
            </Button>
            <Button size="sm" variant="ghost" onClick={onClear} disabled={!!busy}>
              <XIcon aria-hidden="true" />
              {t('tasksBulk.clear')}
            </Button>
          </div>
        </div>
      )}

      {failures.length > 0 && (
        <Alert variant="destructive">
          <AlertTitle>{t('tasksBulk.failedTitle', { count: failures.length, n: formatNumber(failures.length) })}</AlertTitle>
          <AlertDescription>
            <ul className="list-disc ps-5">
              {failures.map((f) => (
                <li key={f.ref}>
                  <span dir="ltr" className="font-mono text-xs">{f.ref}</span>: {f.error}
                </li>
              ))}
            </ul>
          </AlertDescription>
        </Alert>
      )}

      <Dialog open={assignOpen} onOpenChange={(open) => !busy && setAssignOpen(open)}>
        <DialogContent>
          <form
            className="flex flex-col gap-4"
            onSubmit={(e) => {
              e.preventDefault()
              if (userId.trim()) void run('Assign')
            }}
          >
            <DialogHeader>
              <DialogTitle>{t('tasksBulk.assignTitle', { count: selected.size, n: formatNumber(selected.size) })}</DialogTitle>
              <DialogDescription>{t('tasksBulk.assignDescription')}</DialogDescription>
            </DialogHeader>
            <TextInput id="bulk-assign-user" label={t('tasksBulk.officerId')} hint={t('tasksBulk.officerIdHint')} isRequired value={userId} onChange={setUserId} dir="ltr" />
            <TextInput id="bulk-assign-name" label={t('tasksBulk.officerName')} value={userName} onChange={setUserName} />
            <DialogFooter>
              <Button type="button" variant="outline" onClick={() => setAssignOpen(false)} disabled={!!busy}>
                {t('common.cancel')}
              </Button>
              <Button type="submit" disabled={!userId.trim() || !!busy}>
                {busy === 'Assign' && <Spinner />}
                {t('tasksBulk.assignConfirm')}
              </Button>
            </DialogFooter>
          </form>
        </DialogContent>
      </Dialog>
    </div>
  )
}
