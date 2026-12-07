import { accessApi, humanizeKey, useAsync, useLocale, useServerList, type AuditActor, type AuditChange, type AuditEntry, type ListQuery } from '@/shared'
import { ClockCounterClockwiseIcon, GearSixIcon, IdentificationBadgeIcon, UserIcon } from '@phosphor-icons/react'
import { useCallback, useState } from 'react'
import { useSearchParams } from 'react-router'
import { DataTable } from '@/components/app/DataTable'
import { Page, PageHeader } from '@/components/app/Page'
import { ToneBadge, type Tone } from '@/components/app/StatusBadges'
import { Sheet, SheetContent, SheetDescription, SheetHeader, SheetTitle } from '@/components/ui/sheet'
import { Skeleton } from '@/components/ui/skeleton'
import { Tabs, TabsList, TabsTrigger } from '@/components/ui/tabs'
import { AuditRetentionPanel } from './AuditRetentionPanel'

const actorTone: Record<string, Tone> = { staff: 'techblue', citizen: 'gold', system: 'slate' }
const actorIcon = { staff: IdentificationBadgeIcon, citizen: UserIcon, system: GearSixIcon }

/** "ServiceApplication:0193…" → ["ServiceApplication", "0193…"]; a part of a record reads "ServiceApplication.StatusChange". */
const splitSubject = (subject: string) => {
  const at = subject.indexOf(':')
  return at < 0 ? [subject, ''] : [subject.slice(0, at), subject.slice(at + 1)]
}

const shortKey = (key: string) => (key.length > 13 ? `${key.slice(0, 8)}…` : key)

/**
 * The audit log: every change saved anywhere on the platform, who made it (officer, applicant or the system), through
 * which action, and the old and new values. Read-only; entries come from each module's outbox, committed with the change.
 */
export default function AuditLog() {
  const { t, formatDateTime, formatNumber } = useLocale()
  const [params, setParams] = useSearchParams()
  const archive = params.get('view') === 'archive'
  const fetcher = useCallback((query: ListQuery, signal: AbortSignal) => (archive ? accessApi.auditArchive(query, signal) : accessApi.audit(query, signal)), [archive])
  const list = useServerList<AuditEntry>(fetcher, { key: archive ? 'archive' : 'log', defaults: { sort: ['-at'], facets: ['module', 'actorKind'] } })
  const [open, setOpen] = useState<string | null>(null)

  const moduleName = (m: string) => t(`audit.module.${m}`, { defaultValue: humanizeKey(m) })
  const actionName = (action?: string | null) => {
    if (!action) return t('audit.noAction')
    const useCase = action.slice(action.indexOf('.') + 1)
    return t(`audit.action.${action}`, { defaultValue: humanizeKey(useCase) })
  }
  const entityName = (entity: string) => t(`audit.entity.${entity}`, { defaultValue: humanizeKey(entity.split('.').at(-1) ?? entity) })
  const showRecord = (subject: string) => list.setQuery({ filters: { ...list.query.filters, subject: [subject] } })

  return (
    <Page>
      <PageHeader title={t('audit.title')} description={t('audit.lead')} />
      <AuditRetentionPanel onApplied={list.reload} />
      <DataTable
        toolbarStart={
          <Tabs
            value={archive ? 'archive' : 'log'}
            onValueChange={(v) => {
              const next = new URLSearchParams(params)
              if (v === 'archive') next.set('view', 'archive')
              else next.delete('view')
              next.delete('page')
              setParams(next, { replace: true })
            }}
          >
            <TabsList>
              <TabsTrigger value="log">{t('auditRetention.log')}</TabsTrigger>
              <TabsTrigger value="archive">{t('auditRetention.archive')}</TabsTrigger>
            </TabsList>
          </Tabs>
        }
        id="audit-log"
        list={list}
        caption={t('audit.title')}
        searchLabel={t('audit.search')}
        columns={[
          {
            id: 'at',
            header: t('audit.when'),
            sortable: true,
            cell: (e: AuditEntry) => (
              <button type="button" onClick={() => setOpen(e.id)} className="cursor-pointer text-start font-medium tabular-nums underline-offset-4 hover:underline focus-visible:underline">
                {formatDateTime(e.at)}
              </button>
            ),
          },
          { id: 'actor', header: t('audit.who'), cell: (e: AuditEntry) => <Actor actor={e.actor} /> },
          { id: 'action', header: t('audit.action.label'), cell: (e: AuditEntry) => <span className={e.action ? undefined : 'text-muted-foreground'}>{actionName(e.action)}</span> },
          { id: 'module', header: t('audit.module.label'), sortable: true, hideBelow: 'md', cell: (e: AuditEntry) => moduleName(e.module) },
          {
            id: 'subjects',
            header: t('audit.records'),
            hideBelow: 'lg',
            className: 'whitespace-normal',
            cell: (e: AuditEntry) => (
              <span className="flex flex-wrap gap-x-3 gap-y-1 text-xs">
                {e.subjects.slice(0, 3).map((s) => {
                  const [entity, key] = splitSubject(s)
                  return (
                    <button key={s} type="button" onClick={() => showRecord(key ? `${entity}:${key}` : entity)} title={t('audit.showRecord')} className="cursor-pointer text-start text-muted-foreground underline-offset-4 hover:text-foreground hover:underline">
                      {entityName(entity)} {key && <span dir="ltr" className="font-mono">{shortKey(key)}</span>}
                    </button>
                  )
                })}
                {e.changeCount > 3 && <span className="text-muted-foreground">{t('audit.more', { count: e.changeCount - 3, n: formatNumber(e.changeCount - 3) })}</span>}
              </span>
            ),
          },
          { id: 'clientAddress', header: t('audit.from'), hideBelow: 'xl', cell: (e: AuditEntry) => <span dir="ltr" className="font-mono text-xs text-muted-foreground">{e.clientAddress ?? t('common.noValue')}</span> },
        ]}
        rowKey={(e) => e.id}
        filters={[
          { field: 'actorKind', label: t('audit.who'), kind: 'multiSelect', facet: true, formatValue: (v) => t(`audit.actorKind.${v}`, { defaultValue: v }) },
          { field: 'module', label: t('audit.module.label'), kind: 'multiSelect', facet: true, formatValue: moduleName },
          { field: 'actorId', label: t('audit.actorId'), kind: 'text' },
          { field: 'subject', label: t('audit.record'), kind: 'text' },
          { field: 'at', label: t('audit.when'), kind: 'dateRange' },
        ]}
        empty={archive ? { icon: ClockCounterClockwiseIcon, title: t('auditRetention.archiveEmpty'), description: t('auditRetention.archiveEmptyLead') } : { icon: ClockCounterClockwiseIcon, title: t('audit.empty'), description: t('audit.emptyLead') }}
      />
      {open && <AuditEntrySheet id={open} archive={archive} onClose={() => setOpen(null)} actionName={actionName} moduleName={moduleName} entityName={entityName} />}
    </Page>
  )
}

function Actor({ actor }: { actor: AuditActor }) {
  const { t, l } = useLocale()
  const kind = actor.kind in actorIcon ? (actor.kind as keyof typeof actorIcon) : 'system'
  const name = actor.name && Object.keys(actor.name).length ? l(actor.name) : null
  return (
    <span className="flex min-w-0 flex-col items-start gap-1">
      {name && <span className="truncate font-medium" dir="auto">{name}</span>}
      <ToneBadge tone={actorTone[kind] ?? 'slate'} icon={actorIcon[kind]} label={t(`audit.actorKind.${actor.kind}`, { defaultValue: actor.kind })} />
    </span>
  )
}

function AuditEntrySheet({ id, archive, onClose, actionName, moduleName, entityName }: {
  id: string
  archive: boolean
  onClose: () => void
  actionName: (action?: string | null) => string
  moduleName: (module: string) => string
  entityName: (entity: string) => string
}) {
  const { t, formatDateTime } = useLocale()
  const { data, error, loading } = useAsync((signal) => (archive ? accessApi.auditArchivedEntry(id, signal) : accessApi.auditEntry(id, signal)), `${archive ? 'a' : 'l'}:${id}`)

  return (
    <Sheet open onOpenChange={(o) => !o && onClose()}>
      <SheetContent side="right" className="w-full gap-0 overflow-y-auto p-0 sm:max-w-2xl">
        <SheetHeader className="border-b p-6">
          <SheetTitle>{data ? actionName(data.action) : t('audit.entry')}</SheetTitle>
          <SheetDescription>{data ? `${formatDateTime(data.at)} · ${moduleName(data.module)}` : t('audit.lead')}</SheetDescription>
        </SheetHeader>
        <div className="flex flex-col gap-6 p-6">
          {loading && !data && <Skeleton className="h-40 w-full" />}
          {error != null && <p className="text-sm text-destructive">{t('audit.loadError')}</p>}
          {data && (
            <>
              <dl className="grid gap-x-6 gap-y-3 text-sm sm:grid-cols-2">
                <div>
                  <dt className="text-muted-foreground">{t('audit.who')}</dt>
                  <dd className="mt-1"><Actor actor={data.actor} /></dd>
                </div>
                <div>
                  <dt className="text-muted-foreground">{t('audit.actorId')}</dt>
                  <dd className="mt-1 font-mono text-xs break-all" dir="ltr">{data.actor.id ?? t('common.noValue')}</dd>
                </div>
                <div>
                  <dt className="text-muted-foreground">{t('audit.from')}</dt>
                  <dd className="mt-1 font-mono text-xs" dir="ltr">{data.clientAddress ?? t('common.noValue')}</dd>
                </div>
                <div>
                  <dt className="text-muted-foreground">{t('audit.traceId')}</dt>
                  <dd className="mt-1 font-mono text-xs break-all" dir="ltr">{data.traceId ?? t('common.noValue')}</dd>
                </div>
              </dl>
              <section aria-labelledby="audit-changes" className="flex flex-col gap-4">
                <h3 id="audit-changes" className="font-semibold">{t('audit.changes', { count: data.changes.length })}</h3>
                {data.changes.map((c, i) => <ChangeCard key={`${c.entity}-${c.key}-${i}`} change={c} entityName={entityName} />)}
              </section>
            </>
          )}
        </div>
      </SheetContent>
    </Sheet>
  )
}

const operationTone: Record<AuditChange['operation'], Tone> = { Added: 'green', Modified: 'techblue', Deleted: 'red' }

const isoDateTime = /^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}(\.\d+)?(Z|[+-]\d{2}:\d{2})$/
const languageCode = /^[a-z]{2,3}(-[A-Za-z]{2,4})?$/

/** A stored value made readable: names per language on their own lines, lists joined, timestamps in local time. */
function AuditValue({ value }: { value?: string | null }) {
  const { t, formatDateTime, formatList } = useLocale()
  if (value == null || value === '') return <span className="text-muted-foreground">{t('common.noValue')}</span>
  if (isoDateTime.test(value)) return <span className="tabular-nums" title={value}>{formatDateTime(value)}</span>
  if (/^[[{]/.test(value)) {
    try {
      const parsed: unknown = JSON.parse(value)
      if (Array.isArray(parsed) && parsed.every((x) => typeof x === 'string' || typeof x === 'number')) {
        return parsed.length ? <span dir="auto" className="break-words">{formatList(parsed.map(String))}</span> : <span className="text-muted-foreground">{t('common.noValue')}</span>
      }
      if (parsed && typeof parsed === 'object' && !Array.isArray(parsed)) {
        const entries = Object.entries(parsed as Record<string, unknown>)
        if (entries.length && entries.every(([k, v]) => languageCode.test(k) && typeof v === 'string')) {
          return (
            <span className="flex flex-col gap-1">
              {entries.map(([lang, text]) => (
                <span key={lang} className="flex gap-2">
                  <span className="shrink-0 font-mono text-xs text-muted-foreground uppercase" dir="ltr">{lang}</span>
                  <span lang={lang} dir="auto" className="break-words">{text as string}</span>
                </span>
              ))}
            </span>
          )
        }
      }
      return <span dir="ltr" className="font-mono text-xs break-all whitespace-pre-wrap">{JSON.stringify(parsed)}</span>
    } catch {
      // shortened (…) or not JSON: shown as stored
    }
  }
  return <span dir="auto" className="break-words whitespace-pre-wrap">{value}</span>
}

function ChangeCard({ change, entityName }: { change: AuditChange; entityName: (entity: string) => string }) {
  const { t } = useLocale()
  const value = (v?: string | null) => <AuditValue value={v} />
  return (
    <div className="rounded-lg border">
      <div className="flex flex-wrap items-center gap-2 border-b bg-muted/40 px-4 py-2.5">
        <ToneBadge tone={operationTone[change.operation]} label={t(`audit.operation.${change.operation}`, { defaultValue: change.operation })} />
        <span className="font-medium">{entityName(change.entity)}</span>
        {change.key && <span dir="ltr" className="font-mono text-xs text-muted-foreground break-all">{change.key}</span>}
      </div>
      {change.fields.length === 0 ? (
        <p className="px-4 py-3 text-sm text-muted-foreground">{change.operation === 'Deleted' ? t('audit.deleted') : t('audit.noFields')}</p>
      ) : (
        <table className="w-full table-fixed text-sm">
          <caption className="sr-only">{t('audit.fieldsOf', { entity: entityName(change.entity) })}</caption>
          <thead className="text-start text-xs text-muted-foreground">
            <tr>
              <th scope="col" className="w-1/4 px-4 py-2 text-start font-medium">{t('audit.field')}</th>
              {change.operation === 'Modified' && <th scope="col" className="px-4 py-2 text-start font-medium">{t('audit.before')}</th>}
              <th scope="col" className="px-4 py-2 text-start font-medium">{change.operation === 'Modified' ? t('audit.after') : t('audit.value')}</th>
            </tr>
          </thead>
          <tbody>
            {change.fields.map((f) => (
              <tr key={f.name} className="border-t align-top">
                <th scope="row" className="px-4 py-2 text-start font-normal text-muted-foreground">{t(`audit.fieldName.${f.name}`, { defaultValue: humanizeKey(f.name) })}</th>
                {change.operation === 'Modified' && <td className="px-4 py-2">{value(f.old)}</td>}
                <td className="px-4 py-2">{value(f.new)}</td>
              </tr>
            ))}
          </tbody>
        </table>
      )}
    </div>
  )
}
