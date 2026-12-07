import { accessApi, apiJson, processesApi, useAsync, useLocale, type L, type Process, type ProcessDefinition, type ProcessIssue, type ProcessStepType } from '@/shared'
import { ArrowArcLeftIcon, ArrowArcRightIcon, CaretDownIcon, CheckCircleIcon, ClockCounterClockwiseIcon, FloppyDiskIcon, GearSixIcon, GlobeHemisphereEastIcon, MinusCircleIcon, PencilSimpleLineIcon, PlusIcon, PowerIcon, RocketLaunchIcon, TrashIcon, WarningCircleIcon } from '@phosphor-icons/react'
import { useCallback, useEffect, useMemo, useRef, useState } from 'react'
import { useParams } from 'react-router'
import { toast } from 'sonner'
import { P } from '@/access/permissions'
import { useAccess } from '@/access/useAccess'
import { ConfirmDialog } from '@/components/app/ConfirmDialog'
import { DescriptionList, DetailSkeleton, FormSection, Page } from '@/components/app/Page'
import { UnsavedChangesGuard } from '@/components/app/UnsavedChanges'
import { problemText } from '@/components/app/problem'
import { ProblemAlert } from '@/components/app/ProblemAlert'
import { Spinner } from '@/components/app/Spinner'
import { ToneBadge, VersionStateBadge } from '@/components/app/StatusBadges'
import { LField, SelectInput } from '@/components/fields'
import { useEmptyL } from '@/components/useEmptyL'
import { Button } from '@/components/ui/button'
import { Sheet, SheetContent, SheetDescription, SheetHeader, SheetTitle } from '@/components/ui/sheet'
import { Tooltip, TooltipContent, TooltipTrigger } from '@/components/ui/tooltip'
import { DropdownMenu, DropdownMenuContent, DropdownMenuItem, DropdownMenuTrigger } from '@/components/ui/dropdown-menu'
import { useCrumbLabel } from '@/layout/crumbs-context'
import { cn } from '@/lib/utils'
import { positionForNewStep } from './canvasLayout'
import { FlowDiagram } from './FlowDiagram'
import { newStep, removeStep, renameStep, replaceStep, uniqueStepId, withTransition } from './processModel'
import { useQueueNames } from '../queues/queueNames'
import { emptyHistory, record, redo as redoStep, undo as undoStep, type History } from './undoStack'
import { IssueList, StepInspector, type Choice } from './StepInspector'
import { ProcessStatusesEditor } from './ProcessStatusesEditor'
import { STEP_META, STEP_TYPES, stepSummary } from './stepMeta'

type Busy = 'save' | 'publish' | 'discard' | 'toggle'

/** Public notification-type catalogue (code + name), used for the notification step's type list. */
const notificationTypes = async (signal: AbortSignal) => {
  type T = { code: string; name: L; isActive?: boolean }
  const r = await apiJson<T[] | { items: T[] }>('/notifications/types', { auth: false, signal, query: { pageSize: 100 } })
  return Array.isArray(r) ? r : r.items
}

/** Validates as the analyst edits (debounced) so problems show on the diagram before saving. */
function useLiveIssues(definition: ProcessDefinition, initial: ProcessIssue[]) {
  const [issues, setIssues] = useState(initial)
  useEffect(() => {
    const controller = new AbortController()
    const timer = window.setTimeout(() => {
      processesApi
        .validate(definition, controller.signal)
        .then((r) => setIssues(r.issues))
        .catch(() => undefined) // a malformed draft is reported on save; keep the last known issues
    }, 600)
    return () => {
      window.clearTimeout(timer)
      controller.abort()
    }
  }, [definition])
  return issues
}

function Designer({ process, onSaved }: { process: Process; onSaved: (p: Process) => void }) {
  const { t, l, formatDateTime, formatNumber } = useLocale()
  const { has } = useAccess()
  const emptyL = useEmptyL()
  const canDesign = has(P.workflowsDesign)
  const canPublish = has(P.workflowsPublish)
  const metadata = useAsync((signal) => processesApi.metadata(signal), 'process-metadata')
  const roles = useAsync((signal) => (has(P.accessView) ? accessApi.roles(signal) : Promise.resolve([])), 'studio-roles')
  const types = useAsync(notificationTypes, 'studio-notification-types')

  const [definition, setDefinition] = useState<ProcessDefinition>(() => structuredClone(process.draft ?? process.published!))
  const [selected, setSelected] = useState<string>()
  const [panel, setPanel] = useState<'settings' | 'versions'>()
  const [issuesOpen, setIssuesOpen] = useState(false)
  const [focus, setFocus] = useState<{ id: string; nonce: number }>()
  const [restoring, setRestoring] = useState<number>()
  const select = (id: string | undefined) => {
    setSelected(id)
    setPanel(undefined)
  }
  const togglePanel = (next: 'settings' | 'versions') => {
    setSelected(undefined)
    setPanel((current) => (current === next ? undefined : next))
  }

  const [dirty, setDirty] = useState(false)
  const [busy, setBusy] = useState<Busy>()
  const [error, setError] = useState<unknown>()
  const [confirm, setConfirm] = useState<'publish' | 'discard' | 'deactivate' | 'delete-step'>()
  const [submitted, setSubmitted] = useState(false)
  const issues = useLiveIssues(definition, process.draftIssues)

  // Undo / redo over the whole definition (Ctrl+Z, Ctrl+Shift+Z or Ctrl+Y); saving keeps the history.
  const history = useRef<History<ProcessDefinition>>(emptyHistory())
  const [, setHistoryVersion] = useState(0)
  const edit = useCallback((next: ProcessDefinition) => {
    setDefinition((current) => {
      history.current = record(history.current, current)
      return next
    })
    setDirty(true)
    setHistoryVersion((v) => v + 1)
  }, [])
  const step_ = useCallback((how: typeof undoStep) => {
    setDefinition((current) => {
      const r = how(history.current, current)
      if (!r) return current
      history.current = r.history
      return r.value
    })
    setDirty(true)
    setHistoryVersion((v) => v + 1)
  }, [])
  const undo = useCallback(() => step_(undoStep), [step_])
  const redo = useCallback(() => step_(redoStep), [step_])
  useEffect(() => {
    if (!canDesign) return
    const onKey = (e: KeyboardEvent) => {
      if (!(e.ctrlKey || e.metaKey)) return
      const target = e.target as HTMLElement | null
      // Text fields keep their own undo.
      if (target && (target.isContentEditable || ['INPUT', 'TEXTAREA', 'SELECT'].includes(target.tagName))) return
      const key = e.key.toLowerCase()
      if (key === 'z' && !e.shiftKey) {
        e.preventDefault()
        undo()
      } else if ((key === 'z' && e.shiftKey) || key === 'y') {
        e.preventDefault()
        redo()
      }
    }
    document.addEventListener('keydown', onKey)
    return () => document.removeEventListener('keydown', onKey)
  }, [canDesign, undo, redo])
  const step = definition.steps.find((s) => s.id === selected)
  const drawerOpen = !!step || !!panel
  const errors = issues.filter((i) => i.severity === 'Error')
  const processIssues = issues.filter((i) => !i.stepId)
  const readOnly = !canDesign

  const { label: queueLabel } = useQueueNames()
  // Queues are the officer roles; their display names come from the queue settings (Queues page), the role name otherwise.
  const queues: Choice[] = useMemo(() => (roles.data ?? []).map((r) => ({ value: r.code, label: `${queueLabel(r.code) !== r.code ? queueLabel(r.code) : l(r.name) || r.code} · ${r.code}` })), [roles.data, l, queueLabel])
  const notificationChoices: Choice[] = useMemo(() => (types.data ?? []).filter((n) => n.isActive !== false).map((n) => ({ value: n.code, label: l(n.name) || n.code })), [types.data, l])

  const run = async (kind: Busy, action: () => Promise<Process>, message: string) => {
    setBusy(kind)
    setError(undefined)
    try {
      const result = await action()
      toast.success(message)
      onSaved(result)
      return result
    } catch (err) {
      setError(err)
      toast.error(problemText(err, t('common.errorTitle')))
    } finally {
      setConfirm(undefined)
      setBusy(undefined)
    }
  }

  const save = async () => {
    setSubmitted(true)
    const result = await run('save', () => processesApi.saveDraft(definition.id, definition), t('studio.savedToast'))
    if (result) setDirty(false)
  }

  const publish = async () => {
    // Publishing works on the saved draft: save pending edits first so what is published is what is on screen.
    const result = await run(
      'publish',
      async () => {
        if (dirty || !process.draft) await processesApi.saveDraft(definition.id, definition)
        return processesApi.publish(definition.id)
      },
      t('studio.publishedOk'),
    )
    if (result) setDirty(false)
  }

  const discard = async () => {
    const result = await run('discard', () => processesApi.discardDraft(definition.id), t('studio.discarded'))
    if (result?.published) {
      setDefinition(structuredClone(result.published))
      setDirty(false)
    }
  }

  const toggleActive = () =>
    run('toggle', () => (process.summary.isActive ? processesApi.deactivate(definition.id) : processesApi.activate(definition.id)), t(process.summary.isActive ? 'toast.deactivated' : 'toast.activated', { name: l(definition.name) || definition.id }))

  const addStep = (type: ProcessStepType) => {
    const id = uniqueStepId(definition, type === 'waitForResubmission' ? 'wait-resubmission' : type)
    const created = newStep(type, id, emptyL, (code) => ({ code, label: { en: code, ar: code === 'Approve' ? 'موافقة' : code === 'Reject' ? 'رفض' : code }, style: code === 'Reject' ? 'danger' : code === 'Approve' ? 'primary' : 'secondary', requiresNote: code === 'Reject', next: null }))
    const position = positionForNewStep(definition)
    const added = [position ? { ...created, position } : created]
    if (created.type === 'parallel') {
      // A parallel step comes with its join; both branches start empty (straight to the join).
      const joinId = uniqueStepId({ ...definition, steps: [...definition.steps, created] }, `${id}-join`)
      added[0] = { ...added[0], type: 'parallel', join: joinId, branches: created.branches.map((b) => ({ ...b, next: joinId })) } as typeof created
      added.push({ type: 'join', id: joinId, mode: 'all', next: null, ...(position ? { position: { x: position.x, y: position.y + 200 } } : {}) })
    }
    edit({ ...definition, steps: [...definition.steps, ...added], start: definition.start || id })
    select(id)
    setFocus({ id, nonce: Date.now() })
  }

  const status = process.draft ? t('studio.editingDraft', { v: process.summary.draftVersion }) : t('studio.editingPublished', { v: process.summary.publishedVersion })
  const startChoices = definition.steps.map((s) => ({ value: s.id, label: `${stepSummary(s, t, l)} · ${s.id}` }))

  return (
    // From xl the inspector sits beside the canvas; below that it overlays it, so laptops keep the canvas width.
    <div className={cn('flex flex-col gap-3 transition-[padding] duration-300 motion-reduce:transition-none', drawerOpen && 'xl:pe-[28rem]')}>
      {/* Compact header: the canvas gets the height. */}
      <div className="flex flex-wrap items-center justify-between gap-x-4 gap-y-2">
        <div className="flex min-w-0 flex-wrap items-center gap-x-3 gap-y-1">
          <h1 className="truncate text-xl font-semibold tracking-tight">{l(definition.name) || definition.id}</h1>
          <div className="flex flex-wrap items-center gap-1">
            <ToneBadge tone={process.summary.isActive ? 'green' : 'slate'} icon={process.summary.isActive ? CheckCircleIcon : MinusCircleIcon} label={process.summary.isActive ? t('catalog.active') : t('studio.deactivated')} />
            {process.summary.publishedVersion && <ToneBadge tone="techblue" icon={GlobeHemisphereEastIcon} label={t('catalog.published', { v: process.summary.publishedVersion })} />}
            {process.summary.draftVersion && <ToneBadge tone="gold" icon={PencilSimpleLineIcon} label={t('catalog.draft', { v: process.summary.draftVersion })} />}
          </div>
          <p className="w-full text-xs text-muted-foreground">
            <span className="font-mono" dir="ltr">
              {definition.id}
            </span>{' '}
            · {status}
            {dirty && <span className="font-medium text-foreground"> · {t('studio.unsaved')}</span>}
          </p>
        </div>
        <div className="flex flex-wrap items-center gap-2">
          {canPublish && process.summary.publishedVersion && (
            <Button variant="ghost" size="sm" disabled={!!busy} onClick={() => (process.summary.isActive ? setConfirm('deactivate') : void toggleActive())}>
              {busy === 'toggle' ? <Spinner /> : <PowerIcon aria-hidden="true" />}
              {process.summary.isActive ? t('catalog.deactivate') : t('catalog.activate')}
            </Button>
          )}
          {canDesign && process.draft && process.published && (
            <Button variant="outline" size="sm" className="text-destructive hover:text-destructive" disabled={!!busy} onClick={() => setConfirm('discard')}>
              <TrashIcon aria-hidden="true" />
              {t('editor.discard')}
            </Button>
          )}
          {canPublish && (process.draft || dirty) && (
            <Button variant="outline" size="sm" disabled={!!busy || errors.length > 0} onClick={() => setConfirm('publish')} title={errors.length > 0 ? t('studio.fixBeforePublish') : undefined}>
              <RocketLaunchIcon className="rtl:-scale-x-100" aria-hidden="true" />
              {t('editor.publish')}
            </Button>
          )}
          {canDesign && (
            <Button size="sm" disabled={!!busy || !dirty} onClick={() => void save()}>
              {busy === 'save' ? <Spinner /> : <FloppyDiskIcon aria-hidden="true" />}
              {t('editor.saveDraft')}
            </Button>
          )}
        </div>
      </div>
      <UnsavedChangesGuard dirty={dirty && !busy} />
      <ProblemAlert error={error ?? metadata.error} />

      {issues.length > 0 && issuesOpen && (
        <div id="studio-issues" className="max-h-48 overflow-y-auto rounded-lg border bg-card p-2">
          <IssueList issues={issues} onSelect={(id) => (select(id), setFocus({ id, nonce: Date.now() }))} />
        </div>
      )}
      <FlowDiagram
        process={definition}
        issues={issues}
        selected={selected}
        onSelect={select}
        focus={focus}
        readOnly={readOnly}
        onConnect={(from, port, to) => {
          const source = definition.steps.find((x) => x.id === from)
          if (source) edit(replaceStep(definition, withTransition(source, port, to)))
        }}
        onMove={(positions) => edit({ ...definition, steps: definition.steps.map((x) => ({ ...x, position: positions[x.id] ?? x.position })) })}
        onAutoArrange={() => edit({ ...definition, steps: definition.steps.map(({ position: _drop, ...rest }) => rest) })}
        className="h-[calc(100dvh-11rem)] min-h-96"
        toolbar={
          <>
            {canDesign && (
              <DropdownMenu>
                <DropdownMenuTrigger asChild>
                  <Button size="sm" variant="outline">
                    <PlusIcon aria-hidden="true" />
                    {t('studio.addStep')}
                  </Button>
                </DropdownMenuTrigger>
                <DropdownMenuContent align="start">
                  {STEP_TYPES.map((type) => {
                    const TypeIcon = STEP_META[type].icon
                    return (
                      <DropdownMenuItem key={type} onSelect={() => addStep(type)}>
                        <TypeIcon aria-hidden="true" />
                        {t(`studio.type.${type}`)}
                      </DropdownMenuItem>
                    )
                  })}
                </DropdownMenuContent>
              </DropdownMenu>
            )}
            {canDesign && (
              <span className="flex items-center">
                <Tooltip>
                  <TooltipTrigger asChild>
                    <Button variant="ghost" size="icon-sm" disabled={!history.current.past.length} aria-label={t('studioUndo.undo')} onClick={undo}>
                      <ArrowArcLeftIcon className="rtl:-scale-x-100" aria-hidden="true" />
                    </Button>
                  </TooltipTrigger>
                  <TooltipContent>{t('studioUndo.undoHint')}</TooltipContent>
                </Tooltip>
                <Tooltip>
                  <TooltipTrigger asChild>
                    <Button variant="ghost" size="icon-sm" disabled={!history.current.future.length} aria-label={t('studioUndo.redo')} onClick={redo}>
                      <ArrowArcRightIcon className="rtl:-scale-x-100" aria-hidden="true" />
                    </Button>
                  </TooltipTrigger>
                  <TooltipContent>{t('studioUndo.redoHint')}</TooltipContent>
                </Tooltip>
              </span>
            )}
            <Button variant="ghost" size="sm" aria-pressed={panel === 'settings'} onClick={() => togglePanel('settings')}>
              <GearSixIcon aria-hidden="true" />
              {t('studio.processSettings')}
            </Button>
            <Button variant="ghost" size="sm" aria-pressed={panel === 'versions'} onClick={() => togglePanel('versions')}>
              <ClockCounterClockwiseIcon aria-hidden="true" />
              {t('editor.versions')}
            </Button>
            {issues.length > 0 && (
              <Button variant="ghost" size="sm" aria-expanded={issuesOpen} aria-controls="studio-issues" onClick={() => setIssuesOpen((o) => !o)} className={errors.length > 0 ? 'text-destructive hover:text-destructive' : undefined}>
                <WarningCircleIcon weight="bold" aria-hidden="true" />
                {t('studio.issuesTitle', { count: formatNumber(issues.length) })}
                <CaretDownIcon className={cn('transition-transform', issuesOpen && 'rotate-180')} aria-hidden="true" />
              </Button>
            )}
            <span className="hidden px-2 text-xs text-muted-foreground 2xl:inline">{t('studio.canvasHint')}</span>
          </>
        }
      />

      <Sheet modal={false} open={drawerOpen} onOpenChange={(o) => !o && select(undefined)}>
        <SheetContent side="right" className="w-full gap-0 p-0 sm:max-w-md" onInteractOutside={(e) => e.preventDefault()} onOpenAutoFocus={(e) => e.preventDefault()}>
          <SheetHeader className="border-b pe-12">
            <SheetTitle>{step ? stepSummary(step, t, l) : panel === 'versions' ? t('editor.versions') : t('studio.processSettings')}</SheetTitle>
            <SheetDescription>{step ? t('studio.editStep') : panel === 'versions' ? t('studio.versionsLead') : t('studio.processSettingsLead')}</SheetDescription>
          </SheetHeader>
          <div className="min-h-0 flex-1 overflow-y-auto p-4">
            {step ? (
              <StepInspector
                key={step.id}
                process={definition}
                step={step}
                metadata={metadata.data}
                issues={issues.filter((i) => i.stepId === step.id)}
                queues={queues}
                notificationTypes={notificationChoices}
                showErrors={submitted}
                readOnly={readOnly}
                onChange={(next) => edit(replaceStep(definition, next))}
                onRename={(to) => {
                  edit(renameStep(definition, step.id, to))
                  setSelected(to)
                }}
                onDelete={() => setConfirm('delete-step')}
                onSetStart={() => edit({ ...definition, start: step.id })}
                onOpenStep={(id) => (select(id), setFocus({ id, nonce: Date.now() }))}
              />
            ) : panel === 'versions' ? (
              <ol className="flex flex-col gap-3">
                {process.versions.map((v) => (
                  <li key={v.version} className="rounded-lg border p-3">
                    <div className="flex flex-wrap items-center justify-between gap-2">
                      <span className="font-semibold">{t('studio.versionN', { v: formatNumber(v.version) })}</span>
                      <div className="flex items-center gap-2">
                        <VersionStateBadge state={v.state} />
                        {canDesign && v.state !== 'Draft' && (
                          <Button variant="outline" size="sm" disabled={!!busy} onClick={() => setRestoring(v.version)}>
                            <ClockCounterClockwiseIcon aria-hidden="true" />
                            {t('studio.restore')}
                          </Button>
                        )}
                      </div>
                    </div>
                    <dl className="mt-2 grid grid-cols-3 gap-x-3 gap-y-1 text-sm">
                      <dt className="text-muted-foreground">{t('studio.savedAt')}</dt>
                      <dd className="col-span-2">
                        {formatDateTime(v.createdAt)} · {v.createdBy}
                      </dd>
                      {v.publishedAt && (
                        <>
                          <dt className="text-muted-foreground">{t('studio.publishedAt')}</dt>
                          <dd className="col-span-2">
                            {formatDateTime(v.publishedAt)} · {v.publishedBy}
                          </dd>
                        </>
                      )}
                      {v.engineVersion != null && (
                        <>
                          <dt className="text-muted-foreground">{t('studio.engineVersion')}</dt>
                          <dd className="col-span-2">{formatNumber(v.engineVersion)}</dd>
                        </>
                      )}
                    </dl>
                  </li>
                ))}
              </ol>
            ) : (
              <FormSection>
                <IssueList issues={processIssues} />
                <LField id="process-name" label={t('studio.processName')} value={definition.name} onChange={(name) => edit({ ...definition, name })} isRequired showErrors={submitted} />
                <LField id="process-description" label={t('studio.processDescription')} value={definition.description} onChange={(description) => edit({ ...definition, description })} multiline />
                <SelectInput id="process-start" label={t('studio.startStep')} isRequired value={definition.start} onChange={(start) => edit({ ...definition, start })} options={startChoices} isDisabled={readOnly} />
                <ProcessStatusesEditor
                  definition={definition}
                  stages={(metadata.data?.statuses ?? []).filter((s) => s !== 'Submitted')}
                  issues={processIssues}
                  showErrors={submitted}
                  readOnly={readOnly}
                  onChange={edit}
                />
                <DescriptionList
                  columns={1}
                  items={[
                    { term: t('studio.processId'), value: <span className="font-mono" dir="ltr">{definition.id}</span> },
                    { term: t('studio.stepCount'), value: formatNumber(definition.steps.length) },
                    { term: t('studio.lastChanged'), value: `${formatDateTime(process.summary.updatedAt)} · ${process.summary.updatedBy}` },
                  ]}
                />
              </FormSection>
            )}
          </div>
        </SheetContent>
      </Sheet>

      <ConfirmDialog
        open={restoring !== undefined}
        onOpenChange={(o) => !o && setRestoring(undefined)}
        title={t('studio.restore')}
        description={t(dirty ? 'studio.restoreConfirmDirty' : 'studio.restoreConfirm', { v: restoring ?? '' })}
        confirmLabel={t('studio.restore')}
        busy={busy === 'save'}
        onConfirm={async () => {
          const result = await run('save', () => processesApi.restoreVersion(definition.id, restoring!), t('studio.restored', { v: restoring }))
          setRestoring(undefined)
          if (result?.draft) {
            setDefinition(structuredClone(result.draft))
            setDirty(false)
            setPanel(undefined)
          }
        }}
      />
      <ConfirmDialog
        open={confirm === 'publish'}
        onOpenChange={(o) => !o && setConfirm(undefined)}
        title={t('editor.publish')}
        description={t('studio.publishConfirm')}
        confirmLabel={t('editor.publish')}
        busy={busy === 'publish'}
        onConfirm={() => void publish()}
      />
      <ConfirmDialog
        open={confirm === 'discard'}
        onOpenChange={(o) => !o && setConfirm(undefined)}
        title={t('editor.discard')}
        description={t('studio.discardConfirm')}
        confirmLabel={t('editor.discard')}
        destructive
        busy={busy === 'discard'}
        onConfirm={() => void discard()}
      />
      <ConfirmDialog
        open={confirm === 'deactivate'}
        onOpenChange={(o) => !o && setConfirm(undefined)}
        title={t('catalog.deactivate')}
        description={t('studio.deactivateConfirm', { name: l(definition.name) || definition.id })}
        confirmLabel={t('catalog.deactivate')}
        destructive
        busy={busy === 'toggle'}
        onConfirm={() => void toggleActive()}
      />
      <ConfirmDialog
        open={confirm === 'delete-step'}
        onOpenChange={(o) => !o && setConfirm(undefined)}
        title={t('studio.deleteStep')}
        description={t('studio.deleteStepConfirm', { step: step ? `${stepSummary(step, t, l)} (${step.id})` : '' })}
        confirmLabel={t('studio.deleteStep')}
        destructive
        onConfirm={() => {
          if (step) edit(removeStep(definition, step.id))
          select(undefined)
          setConfirm(undefined)
        }}
      />
    </div>
  )
}

export default function ProcessDesigner() {
  const { id } = useParams()
  const { t, l } = useLocale()
  const { data, error, loading, reload } = useAsync((signal) => processesApi.get(id!, signal), `process-${id}`)
  const [saved, setSaved] = useState<Process>()
  const process = saved?.summary.id === id ? saved : data
  useCrumbLabel(process ? l(process.summary.name) || process.summary.id : undefined)

  return (
    <Page className="max-w-none gap-4">
      {loading && !data && <DetailSkeleton />}
      <ProblemAlert error={error} actions={<Button size="sm" variant="outline" onClick={reload}>{t('common.retry')}</Button>} />
      {process && <Designer key={process.summary.id} process={process} onSaved={setSaved} />}
    </Page>
  )
}
