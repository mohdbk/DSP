import { backofficeApi, formParts, referenceApi, tasksApi, useAsync, useLocale, type HumanTask, type TaskOutcome } from '@/shared'
import { CaretDownIcon, CheckCircleIcon } from '@phosphor-icons/react'
import { useState } from 'react'
import { toast } from 'sonner'
import { ProblemAlert } from '@/components/app/ProblemAlert'
import { Spinner } from '@/components/app/Spinner'
import { CheckboxInput, TextAreaInput } from '@/components/fields'
import { Button } from '@/components/ui/button'
import { DropdownMenu, DropdownMenuContent, DropdownMenuItem, DropdownMenuTrigger } from '@/components/ui/dropdown-menu'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'

const variantFor = (o: TaskOutcome) => (o.style === 'danger' ? 'destructive' : o.style === 'primary' ? 'default' : 'outline')

/**
 * Outcome buttons (or, in dense tables, one "Complete task" menu) for a claimed task; confirmation dialog with a note
 * (required when the outcome says so), the reasons picked from the outcome's reason list, and, for a return for
 * correction, the parts of the form the citizen must correct.
 */
export function TaskOutcomes({ task, onCompleted, size = 'sm', compact }: { task: HumanTask; onCompleted: (outcome?: TaskOutcome) => void; size?: 'sm' | 'default'; compact?: boolean }) {
  const { t, l, dir, lang } = useLocale()
  const [outcome, setOutcome] = useState<TaskOutcome>()
  const [note, setNote] = useState('')
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<unknown>()
  const [touched, setTouched] = useState(false)
  const [reasons, setReasons] = useState<string[]>([])
  const [fields, setFields] = useState<string[]>([])
  const noteId = `note-${task.id}`
  const reasonsId = `reasons-${task.id}`
  const missingNote = !!outcome?.requiresNote && !note.trim()
  const missingReasons = !!outcome?.reasonsRequired && reasons.length === 0

  // The reason list and the application's form are only loaded once an outcome that needs them is chosen.
  const reasonList = useAsync((signal) => (outcome?.reasonList ? referenceApi.list(outcome.reasonList, signal) : Promise.resolve(undefined)), outcome?.reasonList ?? '')
  const application = useAsync(
    (signal) => (outcome?.selectFields ? backofficeApi.application(task.applicationId, signal) : Promise.resolve(undefined)),
    outcome?.selectFields ? task.applicationId : '',
  )
  const parts = application.data ? formParts(application.data.form.schema, lang, (k) => t(`formParts.${k}`, { defaultValue: '' }) || undefined) : []

  const toggle = (list: string[], value: string, on: boolean) => (on ? [...list.filter((x) => x !== value), value] : list.filter((x) => x !== value))

  const choose = (o: TaskOutcome) => {
    setOutcome(o)
    setTouched(false)
    setError(undefined)
    setReasons([])
    setFields([])
  }

  const complete = async () => {
    if (!outcome) return
    setTouched(true)
    if (missingReasons) {
      document.getElementById(reasonsId)?.querySelector<HTMLElement>('button')?.focus()
      return
    }
    if (missingNote) {
      document.getElementById(noteId)?.focus()
      return
    }
    setBusy(true)
    setError(undefined)
    try {
      await tasksApi.complete(task.id, outcome.code, note.trim() || undefined, { reasons, correctionFields: fields })
      toast.success(t('toast.taskCompleted', { outcome: l(outcome.label), ref: task.referenceNumber }))
      const done = outcome
      setOutcome(undefined)
      setNote('')
      onCompleted(done)
    } catch (err) {
      setError(err)
    } finally {
      setBusy(false)
    }
  }

  return (
    <>
      {compact ? (
        <DropdownMenu dir={dir}>
          <DropdownMenuTrigger asChild>
            <Button size={size}>
              <CheckCircleIcon aria-hidden="true" />
              {t('tasks.complete')}
              <CaretDownIcon className="size-3.5" aria-hidden="true" />
            </Button>
          </DropdownMenuTrigger>
          <DropdownMenuContent align="end" className="min-w-48">
            {task.outcomes.map((o) => (
              <DropdownMenuItem key={o.code} variant={o.style === 'danger' ? 'destructive' : 'default'} onSelect={() => choose(o)}>
                {l(o.label)}
              </DropdownMenuItem>
            ))}
          </DropdownMenuContent>
        </DropdownMenu>
      ) : (
        <div className="flex flex-wrap gap-2">
          {task.outcomes.map((o) => (
            <Button key={o.code} size={size} variant={variantFor(o)} onClick={() => choose(o)}>
              {l(o.label)}
            </Button>
          ))}
        </div>
      )}
      <Dialog open={!!outcome} onOpenChange={(open) => !open && !busy && setOutcome(undefined)}>
        <DialogContent>
          {outcome && (
            <form noValidate
              className="flex flex-col gap-4"
              onSubmit={(e) => {
                e.preventDefault()
                void complete()
              }}
            >
              <DialogHeader>
                <DialogTitle>{t('tasks.confirmOutcome', { outcome: l(outcome.label) })}</DialogTitle>
                <DialogDescription>
                  {l(task.title)} · <span dir="ltr">{task.referenceNumber}</span>
                </DialogDescription>
              </DialogHeader>
              {task.instructions && l(task.instructions) && <p className="rounded-md bg-muted p-3 text-sm">{l(task.instructions)}</p>}
              <ProblemAlert error={error} className="my-0" />
              {outcome.reasonList && (
                <fieldset id={reasonsId} className="flex flex-col gap-2.5" aria-describedby={touched && missingReasons ? `${reasonsId}-error` : undefined}>
                  <legend className="mb-1 text-sm font-medium">
                    {t('tasks.reasonsLabel')}
                    {!outcome.reasonsRequired && <span className="ms-1 font-normal text-muted-foreground">{t('tasks.optional')}</span>}
                  </legend>
                  {reasonList.loading && !reasonList.data ? (
                    <Spinner />
                  ) : (
                    (reasonList.data?.items ?? []).map((item) => (
                      <CheckboxInput
                        key={item.code}
                        id={`${reasonsId}-${item.code}`}
                        label={item.labels[lang] ?? item.labels.en ?? item.code}
                        checked={reasons.includes(item.code)}
                        onChange={(on) => setReasons((r) => toggle(r, item.code, on))}
                      />
                    ))
                  )}
                  {touched && missingReasons && (
                    <p id={`${reasonsId}-error`} className="text-sm text-destructive">
                      {t('tasks.reasonsRequired')}
                    </p>
                  )}
                </fieldset>
              )}
              {outcome.selectFields && (
                <fieldset className="flex flex-col gap-2.5">
                  <legend className="mb-1 text-sm font-medium">{t('tasks.fieldsLabel')}</legend>
                  <p className="-mt-1 text-xs text-muted-foreground">{t('tasks.fieldsHint')}</p>
                  {application.loading && !application.data ? (
                    <Spinner />
                  ) : (
                    parts.map((p) => (
                      <CheckboxInput
                        key={p.key}
                        id={`fields-${task.id}-${p.key}`}
                        label={p.title}
                        checked={fields.includes(p.key)}
                        onChange={(on) => setFields((f) => toggle(f, p.key, on))}
                      />
                    ))
                  )}
                </fieldset>
              )}
              <TextAreaInput
                id={noteId}
                label={t('tasks.noteLabel')}
                hint={outcome.requiresNote ? undefined : t('tasks.noteOptional')}
                isRequired={outcome.requiresNote}
                value={note}
                rows={4}
                onChange={setNote}
                onBlur={() => setTouched(true)}
                error={touched && missingNote ? t('tasks.noteRequired') : undefined}
              />
              <DialogFooter>
                <Button type="button" variant="outline" disabled={busy} onClick={() => setOutcome(undefined)}>
                  {t('common.cancel')}
                </Button>
                <Button type="submit" variant={outcome.style === 'danger' ? 'destructive' : 'default'} disabled={busy}>
                  {busy && <Spinner />}
                  {l(outcome.label)}
                </Button>
              </DialogFooter>
            </form>
          )}
        </DialogContent>
      </Dialog>
    </>
  )
}
