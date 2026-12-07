import { ApiError, connectorsApi, fetchList, useLocale, useServerList, type ListQuery, type RestConnector, type RestMethod, type RestTestResult } from '@/shared'
import { CheckCircleIcon, FlaskIcon, PencilSimpleIcon, PlugIcon, PlusIcon, PowerIcon, TrashIcon, XCircleIcon } from '@phosphor-icons/react'
import { useCallback, useState } from 'react'
import { toast } from 'sonner'
import { P } from '@/access/permissions'
import { useAccess } from '@/access/useAccess'
import { DataTable, NameCell, type DataColumn, type FilterDef, type RowAction } from '@/components/app/DataTable'
import { DeactivateConfirm } from '@/components/app/DeactivateConfirm'
import { Page, PageHeader } from '@/components/app/Page'
import { problemText } from '@/components/app/problem'
import { Spinner } from '@/components/app/Spinner'
import { ToneBadge } from '@/components/app/StatusBadges'
import { LField, SelectInput, TextAreaInput, TextInput } from '@/components/fields'
import { useEmptyL } from '@/components/useEmptyL'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'

const CODE = /^[a-z][a-z0-9]*(-[a-z0-9]+)*$/

interface HeaderRow {
  name: string
  value: string
}

/** Creates or edits a connection: code, names, base address, headers (secrets referenced, never pasted) and time-out. */
function ConnectorDialog({ connector, onClose, onSaved }: { connector?: RestConnector; onClose: () => void; onSaved: () => void }) {
  const { t } = useLocale()
  const emptyL = useEmptyL()
  const [code, setCode] = useState(connector?.code ?? '')
  const [name, setName] = useState(connector?.name ?? emptyL())
  const [baseUrl, setBaseUrl] = useState(connector?.baseUrl ?? 'https://')
  const [headers, setHeaders] = useState<HeaderRow[]>(Object.entries(connector?.headers ?? {}).map(([n, value]) => ({ name: n, value })))
  const [timeout, setTimeoutSeconds] = useState(String(connector?.timeoutSeconds ?? 10))
  const [errors, setErrors] = useState<Record<string, string>>({})
  const [busy, setBusy] = useState(false)
  const updateHeader = (i: number, next: HeaderRow) => setHeaders((all) => all.map((h, j) => (j === i ? next : h)))

  const save = async () => {
    const local: Record<string, string> = {}
    if (!connector && !CODE.test(code)) local.code = t('connections.codeInvalid')
    const seconds = Number(timeout)
    if (!Number.isInteger(seconds) || seconds < 1 || seconds > 60) local.timeoutSeconds = t('connections.timeoutInvalid')
    setErrors(local)
    if (Object.keys(local).length > 0) return
    setBusy(true)
    try {
      const rows = headers.filter((h) => h.name.trim())
      await connectorsApi.save(connector?.code ?? code, {
        name,
        baseUrl: baseUrl.trim(),
        headers: Object.fromEntries(rows.map((h) => [h.name.trim(), h.value])),
        timeoutSeconds: seconds,
      })
      toast.success(t('connections.saved', { code: connector?.code ?? code }))
      onSaved()
      onClose()
    } catch (err) {
      const fields = err instanceof ApiError ? err.problem.errors : undefined
      if (fields) setErrors(Object.fromEntries(Object.entries(fields).map(([k, v]) => [k.charAt(0).toLowerCase() + k.slice(1), v[0]])))
      toast.error(problemText(err, t('common.errorTitle')))
    } finally {
      setBusy(false)
    }
  }

  return (
    <Dialog open onOpenChange={(open) => !open && !busy && onClose()}>
      <DialogContent size="lg">
        <DialogHeader>
          <DialogTitle>{connector ? t('connections.editTitle', { code: connector.code }) : t('connections.newTitle')}</DialogTitle>
          <DialogDescription>{t('connections.editDescription')}</DialogDescription>
        </DialogHeader>
        <div className="flex flex-col gap-4">
          {!connector && <TextInput id="conn-code" label={t('connections.code')} hint={t('connections.codeHint')} isRequired value={code} onChange={(v) => setCode(v.trim())} error={errors.code} dir="ltr" />}
          <LField id="conn-name" label={t('connections.name')} isRequired value={name} onChange={setName} showErrors={!!errors.name} errors={errors.name ? { en: errors.name } : undefined} />
          <TextInput id="conn-url" label={t('connections.baseUrl')} hint={t('connections.baseUrlHint')} isRequired value={baseUrl} onChange={setBaseUrl} error={errors.baseUrl} dir="ltr" />
          <TextInput id="conn-timeout" label={t('connections.timeout')} hint={t('connections.timeoutHint')} type="number" isRequired value={timeout} onChange={setTimeoutSeconds} error={errors.timeoutSeconds} dir="ltr" />
          <fieldset className="flex flex-col gap-3 rounded-lg border p-3">
            <legend className="px-1 text-sm font-medium">{t('connections.headers')}</legend>
            <p className="text-xs text-muted-foreground">{t('connections.headersHint')}</p>
            {headers.map((h, i) => (
              <div key={i} className="grid items-end gap-2 sm:grid-cols-[1fr_1.4fr_auto]">
                <TextInput id={`conn-h-${i}-name`} label={t('connections.headerName')} value={h.name} onChange={(v) => updateHeader(i, { ...h, name: v })} dir="ltr" />
                <TextInput id={`conn-h-${i}-value`} label={t('connections.headerValue')} value={h.value} onChange={(v) => updateHeader(i, { ...h, value: v })} dir="ltr" placeholder="{secret:Connectors:Licensing:ApiKey}" />
                <Button type="button" size="icon-sm" variant="ghost" aria-label={t('connections.removeHeader')} onClick={() => setHeaders((all) => all.filter((_, j) => j !== i))}>
                  <TrashIcon aria-hidden="true" />
                </Button>
              </div>
            ))}
            {errors.headers && <p className="text-sm text-destructive">{errors.headers}</p>}
            <Button type="button" variant="outline" size="sm" className="self-start" onClick={() => setHeaders((all) => [...all, { name: '', value: '' }])}>
              <PlusIcon aria-hidden="true" />
              {t('connections.addHeader')}
            </Button>
          </fieldset>
        </div>
        <DialogFooter>
          <Button variant="outline" onClick={onClose} disabled={busy}>
            {t('common.cancel')}
          </Button>
          <Button onClick={() => void save()} disabled={busy}>
            {busy && <Spinner />}
            {t('common.save')}
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  )
}

/** Tries a connection with a literal path (no placeholders) to check its address and headers. */
function TestDialog({ connector, onClose }: { connector: RestConnector; onClose: () => void }) {
  const { t } = useLocale()
  const [method, setMethod] = useState<RestMethod>('get')
  const [path, setPath] = useState('/')
  const [body, setBody] = useState('')
  const [busy, setBusy] = useState(false)
  const [result, setResult] = useState<RestTestResult>()

  const run = async () => {
    setBusy(true)
    setResult(undefined)
    try {
      setResult(await connectorsApi.test(connector.code, method, path.trim(), method === 'get' ? null : body))
    } catch (err) {
      toast.error(problemText(err, t('common.errorTitle')))
    } finally {
      setBusy(false)
    }
  }

  const pretty = (text?: string | null) => {
    if (!text) return ''
    try {
      return JSON.stringify(JSON.parse(text), null, 2)
    } catch {
      return text
    }
  }

  return (
    <Dialog open onOpenChange={(open) => !open && !busy && onClose()}>
      <DialogContent size="lg">
        <DialogHeader>
          <DialogTitle>{t('connections.testTitle', { code: connector.code })}</DialogTitle>
          <DialogDescription dir="ltr" className="font-mono text-xs">
            {connector.baseUrl}
          </DialogDescription>
        </DialogHeader>
        <div className="flex flex-col gap-4">
          <div className="grid gap-4 sm:grid-cols-[auto_1fr]">
            <SelectInput id="test-method" label={t('studioRest.method')} value={method} onChange={(m) => setMethod(m as RestMethod)} options={(['get', 'post', 'put'] as const).map((m) => ({ value: m, label: m.toUpperCase() }))} />
            <TextInput id="test-path" label={t('studioRest.path')} hint={t('connections.testPathHint')} isRequired value={path} onChange={setPath} dir="ltr" />
          </div>
          {method !== 'get' && <TextAreaInput id="test-body" label={t('studioRest.body')} value={body} onChange={setBody} dir="ltr" mono rows={5} />}
          {result && (
            <div className="flex flex-col gap-2 rounded-lg border p-3" role="status">
              <div className="flex flex-wrap items-center gap-2">
                <ToneBadge tone={result.succeeded ? 'green' : 'red'} icon={result.succeeded ? CheckCircleIcon : XCircleIcon} label={result.succeeded ? t('connections.testSucceeded') : t('connections.testFailed')} />
                <span className="text-sm">{result.status ? t('connections.testStatus', { status: result.status }) : t('connections.testNoAnswer')}</span>
              </div>
              {result.error && <p className="text-sm text-destructive">{result.error}</p>}
              {result.body && (
                <pre dir="ltr" className="max-h-80 overflow-auto rounded bg-muted p-2 font-mono text-xs whitespace-pre-wrap">
                  {pretty(result.body)}
                </pre>
              )}
            </div>
          )}
        </div>
        <DialogFooter>
          <Button variant="outline" onClick={onClose} disabled={busy}>
            {t('common.close')}
          </Button>
          <Button onClick={() => void run()} disabled={busy || !path.startsWith('/')}>
            {busy ? <Spinner /> : <FlaskIcon aria-hidden="true" />}
            {t('connections.runTest')}
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  )
}

/** Connections to external systems that processes call ("External call" steps). */
export default function ConnectionsPage() {
  const { t, l, formatDateTime } = useLocale()
  const { has } = useAccess()
  const canEdit = has(P.workflowsConnectorsManage)
  const fetcher = useCallback((query: ListQuery, signal: AbortSignal) => fetchList<RestConnector>('/workflow/connectors', query, signal), [])
  const list = useServerList<RestConnector>(fetcher, { defaults: { sort: ['code'], facets: ['isActive'] } })
  const [editing, setEditing] = useState<RestConnector | 'new'>()
  const [testing, setTesting] = useState<RestConnector>()
  const [toggling, setToggling] = useState<string>()
  const [confirming, setConfirming] = useState<RestConnector>()

  const toggle = async (c: RestConnector) => {
    setToggling(c.code)
    try {
      await connectorsApi.setActive(c.code, !c.isActive)
      toast.success(c.isActive ? t('connections.deactivated', { code: c.code }) : t('connections.activated', { code: c.code }))
      setConfirming(undefined)
      list.reload()
    } catch (err) {
      toast.error(problemText(err, t('common.errorTitle')))
    } finally {
      setToggling(undefined)
    }
  }

  const add = canEdit && (
    <Button onClick={() => setEditing('new')}>
      <PlusIcon aria-hidden="true" />
      {t('connections.add')}
    </Button>
  )
  const filters: FilterDef[] = [
    { field: 'isActive', label: t('connections.state'), kind: 'select', facet: true, options: [{ value: 'true', label: t('connections.active') }, { value: 'false', label: t('connections.inactive') }] },
  ]
  const columns: DataColumn<RestConnector>[] = [
    {
      id: 'code',
      header: t('connections.name'),
      sortable: true,
      cell: (c) => (
        <NameCell
          name={l(c.name) || c.code}
          secondary={
            <span dir="ltr" className="font-mono">
              {c.code}
            </span>
          }
        />
      ),
    },
    {
      id: 'baseUrl',
      header: t('connections.baseUrl'),
      hideBelow: 'lg',
      className: 'max-w-xs truncate',
      cell: (c) => (
        <span dir="ltr" className="font-mono text-xs" title={c.baseUrl}>
          {c.baseUrl}
        </span>
      ),
    },
    { id: 'isActive', header: t('connections.state'), cell: (c) => <ToneBadge tone={c.isActive ? 'green' : 'slate'} label={c.isActive ? t('connections.active') : t('connections.inactive')} /> },
    { id: 'updatedAt', header: t('connections.updated'), sortable: true, hideBelow: 'md', cell: (c) => <span className="text-xs text-muted-foreground">{`${formatDateTime(c.updatedAt)} · ${c.updatedBy}`}</span> },
  ]
  const rowActions = (c: RestConnector): RowAction[] =>
    canEdit
      ? [
          { label: t('connections.test'), icon: FlaskIcon, onSelect: () => setTesting(c) },
          { label: t('connections.edit'), icon: PencilSimpleIcon, onSelect: () => setEditing(c) },
          c.isActive
            ? { label: t('connections.deactivate'), icon: PowerIcon, destructive: true, separatorBefore: true, onSelect: () => setConfirming(c) }
            : { label: t('connections.activate'), icon: PowerIcon, separatorBefore: true, disabled: toggling === c.code, onSelect: () => void toggle(c) },
        ]
      : []

  return (
    <Page>
      <PageHeader title={t('connections.title')} description={t('connections.lead')} actions={add} />
      <DataTable
        id="connections"
        list={list}
        caption={t('connections.title')}
        columns={columns}
        rowKey={(c) => c.code}
        filters={filters}
        rowActions={canEdit ? rowActions : undefined}
        empty={{ icon: PlugIcon, title: t('connections.empty'), description: t('connections.emptyHint'), action: add || undefined }}
      />
      {editing && <ConnectorDialog connector={editing === 'new' ? undefined : editing} onClose={() => setEditing(undefined)} onSaved={list.reload} />}
      {testing && <TestDialog connector={testing} onClose={() => setTesting(undefined)} />}
      <DeactivateConfirm
        target={confirming ? { code: confirming.code, name: l(confirming.name) || confirming.code } : null}
        by="connector"
        busy={!!confirming && toggling === confirming.code}
        onConfirm={() => confirming && void toggle(confirming)}
        onCancel={() => setConfirming(undefined)}
      />
    </Page>
  )
}
