import { useLocale, useServerList, type L, type ListQuery } from '@/shared'
import { PencilSimpleIcon, PlugsConnectedIcon, PlusIcon, TrashIcon } from '@phosphor-icons/react'
import { useCallback, useState } from 'react'
import { toast } from 'sonner'
import { P } from '@/access/permissions'
import { useAccess } from '@/access/useAccess'
import { DataTable } from '@/components/app/DataTable'
import { Page, PageHeader } from '@/components/app/Page'
import { ToneBadge } from '@/components/app/StatusBadges'
import { ProblemAlert } from '@/components/app/ProblemAlert'
import { Spinner } from '@/components/app/Spinner'
import { CheckboxInput, LField, TextInput } from '@/components/fields'
import { useEmptyL } from '@/components/useEmptyL'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { registryAdminApi, type LookupConnector } from './api'

type Row = { key: string; value: string }

interface Draft {
  isNew: boolean
  code: string
  name: L
  urlTemplate: string
  timeoutSeconds: string
  headers: Row[]
  namePaths: Row[]
  profileMapping: Row[]
  isActive: boolean
}

const toRows = (map: Record<string, string> | undefined): Row[] => Object.entries(map ?? {}).map(([key, value]) => ({ key, value }))
const toMap = (rows: Row[]): Record<string, string> =>
  Object.fromEntries(rows.map((r) => [r.key.trim(), r.value.trim()]).filter(([k, v]) => k && v))

/** Editable key → value rows (headers, name paths, profile mapping). */
function KeyValueRows({
  id,
  legend,
  hint,
  keyLabel,
  valueLabel,
  rows,
  onChange,
}: {
  id: string
  legend: string
  hint?: string
  keyLabel: string
  valueLabel: string
  rows: Row[]
  onChange: (rows: Row[]) => void
}) {
  const { t } = useLocale()
  return (
    <fieldset className="flex flex-col gap-2 rounded-lg border p-3">
      <legend className="px-1 text-sm font-medium">{legend}</legend>
      {hint && <p className="text-xs text-muted-foreground">{hint}</p>}
      {rows.map((row, i) => (
        <div key={i} className="grid grid-cols-[1fr_1fr_auto] items-end gap-2">
          <TextInput id={`${id}-k-${i}`} label={keyLabel} dir="ltr" value={row.key} onChange={(key) => onChange(rows.map((r, j) => (j === i ? { ...r, key } : r)))} />
          <TextInput id={`${id}-v-${i}`} label={valueLabel} dir="ltr" value={row.value} onChange={(value) => onChange(rows.map((r, j) => (j === i ? { ...r, value } : r)))} />
          <Button type="button" variant="ghost" size="icon" aria-label={t('entityConn.removeRow')} onClick={() => onChange(rows.filter((_, j) => j !== i))}>
            <TrashIcon aria-hidden="true" />
          </Button>
        </div>
      ))}
      <div>
        <Button type="button" variant="outline" size="sm" onClick={() => onChange([...rows, { key: '', value: '' }])}>
          <PlusIcon aria-hidden="true" />
          {t('entityConn.addRow')}
        </Button>
      </div>
    </fieldset>
  )
}

/**
 * Lookups in external systems (e.g. the licensing system) that pre-fill entity registration: URL template filled from the
 * entity's identifiers, headers (secrets referenced from configuration, never stored), and how to read the answer.
 */
export default function Connectors() {
  const { t, l } = useLocale()
  const { has } = useAccess()
  const emptyL = useEmptyL()
  const canEdit = has(P.registryTypesManage)
  const fetcher = useCallback((query: ListQuery, signal: AbortSignal) => registryAdminApi.connectorsPage(query, signal), [])
  const list = useServerList<LookupConnector>(fetcher, { defaults: { sort: ['code'] } })
  const reload = list.reload
  const [editing, setEditing] = useState<Draft>()
  const [busy, setBusy] = useState(false)
  const [saveError, setSaveError] = useState<unknown>()
  const [submitted, setSubmitted] = useState(false)

  const open = (c?: LookupConnector) => {
    setSaveError(undefined)
    setSubmitted(false)
    setEditing(
      c
        ? {
            isNew: false,
            code: c.code,
            name: c.name,
            urlTemplate: c.urlTemplate,
            timeoutSeconds: String(c.timeoutSeconds),
            headers: toRows(c.headers),
            namePaths: toRows(c.namePaths),
            profileMapping: toRows(c.profileMapping),
            isActive: c.isActive,
          }
        : {
            isNew: true,
            code: '',
            name: emptyL(),
            urlTemplate: 'https://',
            timeoutSeconds: '10',
            headers: [],
            namePaths: [
              { key: 'en', value: '' },
              { key: 'ar', value: '' },
            ],
            profileMapping: [],
            isActive: true,
          },
    )
  }

  const save = async () => {
    if (!editing) return
    setSubmitted(true)
    setBusy(true)
    setSaveError(undefined)
    try {
      await registryAdminApi.saveConnector(editing.code, {
        name: editing.name,
        urlTemplate: editing.urlTemplate.trim(),
        timeoutSeconds: Number(editing.timeoutSeconds) || 10,
        headers: toMap(editing.headers),
        namePaths: toMap(editing.namePaths),
        profileMapping: toMap(editing.profileMapping),
        isActive: editing.isActive,
      })
      toast.success(t('toast.saved'))
      setEditing(undefined)
      reload()
    } catch (err) {
      setSaveError(err)
    } finally {
      setBusy(false)
    }
  }

  return (
    <Page>
      <PageHeader
        title={t('entityConn.titleLookup')}
        description={t('entityConn.lead')}
        actions={
          canEdit && (
            <Button onClick={() => open()}>
              <PlusIcon aria-hidden="true" />
              {t('entityConn.newLookup')}
            </Button>
          )
        }
      />
      <DataTable
        id="lookup-sources"
        list={list}
        caption={t('entityConn.titleLookup')}
        columns={[
          {
            id: 'code',
            header: t('entityConn.name'),
            sortable: true,
            cell: (c: LookupConnector) => (
              <div className="min-w-0">
                <Button variant="link" className="h-auto p-0 font-medium text-foreground" onClick={() => open(c)} disabled={!canEdit}>
                  {l(c.name) || c.code}
                </Button>
                <span dir="ltr" className="block font-mono text-xs text-muted-foreground">
                  {c.code}
                </span>
              </div>
            ),
          },
          {
            id: 'urlTemplate',
            header: t('entityConn.url'),
            hideBelow: 'lg',
            className: 'max-w-96 truncate',
            cell: (c: LookupConnector) => (
              <span className="font-mono text-xs" dir="ltr" title={c.urlTemplate}>
                {c.urlTemplate}
              </span>
            ),
          },
          { id: 'isActive', header: t('connections.state'), cell: (c: LookupConnector) => <ToneBadge tone={c.isActive ? 'green' : 'slate'} label={c.isActive ? t('connections.active') : t('entityConn.inactive')} /> },
        ]}
        rowKey={(c) => c.code}
        filters={[{ field: 'isActive', label: t('connections.state'), kind: 'select', options: [{ value: 'true', label: t('connections.active') }, { value: 'false', label: t('entityConn.inactive') }] }]}
        rowActions={canEdit ? (c) => [{ label: t('common.edit'), icon: PencilSimpleIcon, onSelect: () => open(c) }] : undefined}
        empty={{ icon: PlugsConnectedIcon, title: t('entityConn.noneLookup') }}
      />

      <Dialog open={!!editing} onOpenChange={(o) => !o && !busy && setEditing(undefined)}>
        <DialogContent size="lg">
          {editing && (
            <form noValidate
              className="flex flex-col gap-4"
              onSubmit={(e) => {
                e.preventDefault()
                void save()
              }}
            >
              <DialogHeader>
                <DialogTitle>{editing.isNew ? t('entityConn.newLookup') : t('entityConn.editLookup')}</DialogTitle>
                <DialogDescription>{t('entityConn.lead')}</DialogDescription>
              </DialogHeader>
              <ProblemAlert error={saveError} className="my-0" />
              <div className="grid gap-4 sm:grid-cols-[2fr_1fr]">
                <TextInput
                  id="conn-code"
                  label={t('entityConn.code')}
                  hint={t('entityConn.codeHint')}
                  isRequired
                  isReadonly={!editing.isNew}
                  dir="ltr"
                  value={editing.code}
                  onChange={(code) => setEditing({ ...editing, code: code.toLowerCase().replace(/[^a-z0-9-]/g, '-') })}
                />
                <TextInput id="conn-timeout" label={t('entityConn.timeout')} type="number" dir="ltr" value={editing.timeoutSeconds} onChange={(timeoutSeconds) => setEditing({ ...editing, timeoutSeconds })} />
              </div>
              <LField id="conn-name" label={t('entityConn.name')} isRequired showErrors={submitted} value={editing.name} onChange={(name) => setEditing({ ...editing, name })} />
              <TextInput id="conn-url" label={t('entityConn.url')} hint={t('entityConn.urlHint')} isRequired dir="ltr" value={editing.urlTemplate} onChange={(urlTemplate) => setEditing({ ...editing, urlTemplate })} />
              <KeyValueRows
                id="conn-headers"
                legend={t('entityConn.headers')}
                hint={t('entityConn.headersHint')}
                keyLabel={t('entityConn.headerName')}
                valueLabel={t('entityConn.headerValue')}
                rows={editing.headers}
                onChange={(headers) => setEditing({ ...editing, headers })}
              />
              <KeyValueRows
                id="conn-names"
                legend={t('entityConn.namePaths')}
                hint={t('entityConn.namePathsHint')}
                keyLabel={t('entityConn.language')}
                valueLabel={t('entityConn.path')}
                rows={editing.namePaths}
                onChange={(namePaths) => setEditing({ ...editing, namePaths })}
              />
              <KeyValueRows
                id="conn-profile"
                legend={t('entityConn.profileMapping')}
                hint={t('entityConn.profileMappingHint')}
                keyLabel={t('entityConn.profileField')}
                valueLabel={t('entityConn.path')}
                rows={editing.profileMapping}
                onChange={(profileMapping) => setEditing({ ...editing, profileMapping })}
              />
              <CheckboxInput id="conn-active" label={t('entityConn.active')} checked={editing.isActive} onChange={(isActive) => setEditing({ ...editing, isActive })} />
              <DialogFooter>
                <Button type="button" variant="outline" disabled={busy} onClick={() => setEditing(undefined)}>
                  {t('common.cancel')}
                </Button>
                <Button type="submit" disabled={busy}>
                  {busy && <Spinner />}
                  {t('common.save')}
                </Button>
              </DialogFooter>
            </form>
          )}
        </DialogContent>
      </Dialog>
    </Page>
  )
}
