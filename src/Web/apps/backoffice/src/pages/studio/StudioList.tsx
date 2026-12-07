import { fetchList, processesApi, useLocale, useServerList, type L, type ListQuery, type ProcessSummary } from '@/shared'
import { CheckCircleIcon, FlowArrowIcon, GlobeHemisphereEastIcon, MinusCircleIcon, PencilSimpleLineIcon, PlusIcon } from '@phosphor-icons/react'
import { useCallback, useState } from 'react'
import { useNavigate } from 'react-router'
import { toast } from 'sonner'
import { P } from '@/access/permissions'
import { useAccess } from '@/access/useAccess'
import { DataTable, NameCell, type DataColumn, type FilterDef } from '@/components/app/DataTable'
import { Page, PageHeader } from '@/components/app/Page'
import { problemText } from '@/components/app/problem'
import { ProblemAlert } from '@/components/app/ProblemAlert'
import { Spinner } from '@/components/app/Spinner'
import { ToneBadge } from '@/components/app/StatusBadges'
import { LField, RadioChoice, TextInput } from '@/components/fields'
import { useEmptyL } from '@/components/useEmptyL'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { KEBAB } from './processModel'
import { processFromTemplate, type ProcessTemplate } from './templates'

function NewProcessDialog({ open, onOpenChange }: { open: boolean; onOpenChange: (open: boolean) => void }) {
  const { t, requiredLanguages } = useLocale()
  const emptyL = useEmptyL()
  const navigate = useNavigate()
  const [id, setId] = useState('')
  const [name, setName] = useState<L>(emptyL)
  const [template, setTemplate] = useState<ProcessTemplate>('standard')
  const [submitted, setSubmitted] = useState(false)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<unknown>()

  const idError = !id ? t('validation.required') : !KEBAB.test(id) ? t('studio.idFormat') : id.startsWith('dsp-') ? t('studio.idReserved') : undefined
  const nameMissing = requiredLanguages.some((lang) => !name[lang]?.trim())

  const create = async () => {
    setSubmitted(true)
    if (idError || nameMissing) {
      document.getElementById(idError ? 'new-process-id' : `new-process-name-${requiredLanguages.find((lang) => !name[lang]?.trim())}`)?.focus()
      return
    }
    setBusy(true)
    setError(undefined)
    try {
      const created = await processesApi.create(processFromTemplate(template, id, name))
      toast.success(t('studio.created'))
      navigate(`/studio/${created.summary.id}`)
    } catch (err) {
      setError(err)
      toast.error(problemText(err, t('common.errorTitle')))
    } finally {
      setBusy(false)
    }
  }

  return (
    <Dialog open={open} onOpenChange={(o) => !busy && onOpenChange(o)}>
      <DialogContent size="lg">
        <form
          noValidate
          className="flex flex-col gap-5"
          onSubmit={(e) => {
            e.preventDefault()
            void create()
          }}
        >
          <DialogHeader>
            <DialogTitle>{t('studio.newProcess')}</DialogTitle>
            <DialogDescription>{t('studio.newProcessLead')}</DialogDescription>
          </DialogHeader>
          <ProblemAlert error={error} />
          <TextInput
            id="new-process-id"
            label={t('studio.processId')}
            hint={t('studio.processIdHint')}
            isRequired
            value={id}
            onChange={(v) => setId(v.toLowerCase().replace(/[^a-z0-9-]/g, '-'))}
            error={submitted ? idError : undefined}
            dir="ltr"
          />
          <LField id="new-process-name" label={t('studio.processName')} value={name} onChange={setName} isRequired showErrors={submitted} />
          <RadioChoice
            id="new-process-template"
            label={t('studio.template')}
            orientation="vertical"
            value={template}
            onChange={setTemplate}
            options={[
              { value: 'standard', label: t('studio.templateStandard') },
              { value: 'timed', label: t('studio.templateTimed') },
              { value: 'licence', label: t('studio.templateLicence') },
              { value: 'blank', label: t('studio.templateBlank') },
            ]}
          />
          <DialogFooter>
            <Button type="button" variant="outline" disabled={busy} onClick={() => onOpenChange(false)}>
              {t('common.cancel')}
            </Button>
            <Button type="submit" disabled={busy}>
              {busy ? <Spinner /> : <PlusIcon aria-hidden="true" />}
              {t('studio.createProcess')}
            </Button>
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  )
}

export default function StudioList() {
  const { t, l, formatDateTime } = useLocale()
  const { has } = useAccess()
  const [creating, setCreating] = useState(false)
  const fetcher = useCallback((query: ListQuery, signal: AbortSignal) => fetchList<ProcessSummary>('/workflow/processes', query, signal), [])
  const list = useServerList<ProcessSummary>(fetcher, { defaults: { sort: ['name'], facets: ['isActive'] } })

  const newButton = has(P.workflowsDesign) && (
    <Button onClick={() => setCreating(true)}>
      <PlusIcon aria-hidden="true" />
      {t('studio.newProcess')}
    </Button>
  )
  const filters: FilterDef[] = [
    { field: 'isActive', label: t('studio.state'), kind: 'select', facet: true, options: [{ value: 'true', label: t('catalog.active') }, { value: 'false', label: t('studio.deactivated') }] },
    { field: 'hasDraft', label: t('studioList.hasDraft'), kind: 'boolean' },
    { field: 'published', label: t('studioList.published'), kind: 'boolean' },
  ]
  const columns: DataColumn<ProcessSummary>[] = [
    {
      id: 'name',
      header: t('studio.processName'),
      sortable: true,
      className: 'max-w-sm whitespace-normal',
      cell: (p) => <NameCell to={`/studio/${p.id}`} name={l(p.name) || p.id} secondary={p.description ? l(p.description) : undefined} />,
    },
    {
      id: 'id',
      header: t('studio.processId'),
      sortable: true,
      hideBelow: 'lg',
      cell: (p) => (
        <span className="font-mono text-xs" dir="ltr">
          {p.id}
        </span>
      ),
    },
    {
      id: 'state',
      header: t('studio.state'),
      cell: (p) => (
        <div className="flex flex-wrap gap-1">
          <ToneBadge tone={p.isActive ? 'green' : 'slate'} icon={p.isActive ? CheckCircleIcon : MinusCircleIcon} label={p.isActive ? t('catalog.active') : t('studio.deactivated')} />
          {p.publishedVersion && <ToneBadge tone="techblue" icon={GlobeHemisphereEastIcon} label={t('catalog.published', { v: p.publishedVersion })} />}
          {p.draftVersion && <ToneBadge tone="gold" icon={PencilSimpleLineIcon} label={t('catalog.draft', { v: p.draftVersion })} />}
        </div>
      ),
    },
    {
      id: 'updatedAt',
      header: t('studio.lastChanged'),
      sortable: true,
      hideBelow: 'md',
      cell: (p) => (
        <span className="text-sm text-muted-foreground">
          <span className="tabular-nums">{formatDateTime(p.updatedAt)}</span>
          <span className="block truncate text-xs">{p.updatedBy}</span>
        </span>
      ),
    },
  ]

  return (
    <Page>
      <PageHeader title={t('studio.title')} description={t('studio.intro')} actions={newButton} />
      <DataTable
        id="processes"
        list={list}
        caption={t('studio.title')}
        columns={columns}
        rowKey={(p) => p.id}
        filters={filters}
        empty={{ icon: FlowArrowIcon, title: t('studio.emptyTitle'), description: t('studio.emptyText'), action: newButton || undefined }}
      />
      <NewProcessDialog key={creating ? 'open' : 'closed'} open={creating} onOpenChange={setCreating} />
    </Page>
  )
}
