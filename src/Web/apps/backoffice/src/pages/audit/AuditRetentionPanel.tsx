import { ArchiveIcon, ArrowClockwiseIcon, PencilSimpleIcon } from '@phosphor-icons/react'
import { useState } from 'react'
import { toast } from 'sonner'
import { P } from '@/access/permissions'
import { useAccess } from '@/access/useAccess'
import { problemText } from '@/components/app/problem'
import { ProblemAlert } from '@/components/app/ProblemAlert'
import { Spinner } from '@/components/app/Spinner'
import { CheckboxInput, TextInput } from '@/components/fields'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { Skeleton } from '@/components/ui/skeleton'
import { accessApi, problemFieldErrors, useAsync, useLocale, type AuditRetention } from '@/shared'

/**
 * How long the audit log keeps entries: a summary under the page header, and a dialog to change it. Entries older than
 * the log period move to the archive once a day; the archive keeps them for good unless a period is set.
 */
export function AuditRetentionPanel({ onApplied }: { onApplied: () => void }) {
  const { t, formatDateTime, formatNumber } = useLocale()
  const { has } = useAccess()
  const canManage = has(P.auditRetentionManage)
  const policy = useAsync((signal) => accessApi.auditRetention(signal), 'audit-retention')
  const [editing, setEditing] = useState(false)
  const [applying, setApplying] = useState(false)

  const apply = async () => {
    setApplying(true)
    try {
      const run = await accessApi.applyAuditRetention()
      toast.success(
        run.archived || run.deleted
          ? t('auditRetention.appliedToast', { archived: formatNumber(run.archived), deleted: formatNumber(run.deleted) })
          : t('auditRetention.nothingToApply'),
      )
      policy.reload()
      onApplied()
    } catch (err) {
      toast.error(problemText(err, t('common.errorTitle')))
    } finally {
      setApplying(false)
    }
  }

  if (policy.error) return <ProblemAlert error={policy.error} className="my-0" />
  if (!policy.data) return <Skeleton className="h-16 w-full rounded-xl" />
  const p = policy.data

  return (
    <section aria-labelledby="audit-retention-title" className="flex flex-wrap items-start gap-x-6 gap-y-3 rounded-xl border bg-card p-4 shadow-xs">
      <ArchiveIcon className="mt-0.5 size-5 shrink-0 text-muted-foreground" aria-hidden="true" />
      <div className="min-w-0 flex-1 space-y-1">
        <h2 id="audit-retention-title" className="text-sm font-semibold">
          {t('auditRetention.title')}
        </h2>
        <p className="text-sm">
          {p.archiveYears == null
            ? t('auditRetention.summaryForGood', { count: p.keepYears, n: formatNumber(p.keepYears) })
            : t('auditRetention.summary', { count: p.keepYears, n: formatNumber(p.keepYears), archive: formatNumber(p.archiveYears) })}
        </p>
        <p className="text-xs text-muted-foreground">
          {t('auditRetention.counts', { live: formatNumber(p.counts.live), archived: formatNumber(p.counts.archived) })}
          {' · '}
          {p.lastRun
            ? t('auditRetention.lastRun', { at: formatDateTime(p.lastRun.ranAt), archived: formatNumber(p.lastRun.archived), deleted: formatNumber(p.lastRun.deleted) })
            : t('auditRetention.neverRun')}
        </p>
      </div>
      {canManage && (
        <div className="flex flex-wrap gap-2">
          <Button variant="outline" size="sm" onClick={() => void apply()} disabled={applying}>
            {applying ? <Spinner /> : <ArrowClockwiseIcon aria-hidden="true" />}
            {t('auditRetention.applyNow')}
          </Button>
          <Button variant="outline" size="sm" onClick={() => setEditing(true)}>
            <PencilSimpleIcon aria-hidden="true" />
            {t('auditRetention.change')}
          </Button>
        </div>
      )}
      {editing && (
        <RetentionDialog
          policy={p}
          onClose={() => setEditing(false)}
          onSaved={(saved) => {
            policy.reload()
            setEditing(false)
            toast.success(t('auditRetention.savedToast', { n: formatNumber(saved.keepYears) }))
          }}
        />
      )}
    </section>
  )
}

function RetentionDialog({ policy, onClose, onSaved }: { policy: AuditRetention; onClose: () => void; onSaved: (p: AuditRetention) => void }) {
  const { t } = useLocale()
  const [keepYears, setKeepYears] = useState(String(policy.keepYears))
  const [forGood, setForGood] = useState(policy.archiveYears == null)
  const [archiveYears, setArchiveYears] = useState(String(policy.archiveYears ?? 10))
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<unknown>()
  const fieldErrors = problemFieldErrors(error)

  const save = async () => {
    setBusy(true)
    setError(undefined)
    try {
      onSaved(await accessApi.updateAuditRetention({ keepYears: Number(keepYears) || 0, archiveYears: forGood ? null : Number(archiveYears) || 0 }))
    } catch (err) {
      setError(err)
    } finally {
      setBusy(false)
    }
  }

  return (
    <Dialog open onOpenChange={(o) => !o && !busy && onClose()}>
      <DialogContent>
        <form noValidate
          className="flex flex-col gap-4"
          onSubmit={(e) => {
            e.preventDefault()
            void save()
          }}
        >
          <DialogHeader>
            <DialogTitle>{t('auditRetention.title')}</DialogTitle>
            <DialogDescription>{t('auditRetention.dialogLead')}</DialogDescription>
          </DialogHeader>
          <ProblemAlert error={Object.keys(fieldErrors).length ? undefined : error} className="my-0" />
          <TextInput
            id="retention-keep"
            type="number"
            label={t('auditRetention.keepYears')}
            hint={t('auditRetention.keepYearsHint')}
            isRequired
            value={keepYears}
            onChange={setKeepYears}
            error={fieldErrors.keepYears}
            className="max-w-48"
          />
          <CheckboxInput id="retention-forever" label={t('auditRetention.forGood')} description={t('auditRetention.forGoodHint')} checked={forGood} onChange={setForGood} />
          {!forGood && (
            <TextInput
              id="retention-archive"
              type="number"
              label={t('auditRetention.archiveYears')}
              hint={t('auditRetention.archiveYearsHint')}
              isRequired
              value={archiveYears}
              onChange={setArchiveYears}
              error={fieldErrors.archiveYears}
              className="max-w-48"
            />
          )}
          <DialogFooter>
            <Button type="button" variant="outline" onClick={onClose} disabled={busy}>
              {t('common.cancel')}
            </Button>
            <Button type="submit" disabled={busy}>
              {busy && <Spinner />}
              {t('common.save')}
            </Button>
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  )
}
