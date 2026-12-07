import { useLocale, useServerList, type L, type ListQuery } from '@/shared'
import { ListBulletsIcon, PlusIcon } from '@phosphor-icons/react'
import { useCallback, useState } from 'react'
import { useNavigate } from 'react-router'
import { toast } from 'sonner'
import { DataTable, NameCell } from '@/components/app/DataTable'
import { Page, PageHeader } from '@/components/app/Page'
import { ServerCombobox } from '@/components/app/ServerCombobox'
import { useLabels } from '@/components/app/useLabels'
import { ProblemAlert } from '@/components/app/ProblemAlert'
import { Spinner } from '@/components/app/Spinner'
import { LField, TextInput } from '@/components/fields'
import { useEmptyL } from '@/components/useEmptyL'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { referenceAdminApi, type ReferenceListSummary } from './api'

const CODE = /^[a-z][a-z0-9]*(-[a-z0-9]+)*$/

/** Reference lists (legal forms, sectors, emirates…) that forms use through "x-dsp-list" fields. */
export default function ReferenceLists() {
  const { t, l, formatNumber } = useLocale()
  const emptyL = useEmptyL()
  const navigate = useNavigate()
  const fetcher = useCallback((query: ListQuery, signal: AbortSignal) => referenceAdminApi.listsPage(query, signal), [])
  const list = useServerList<ReferenceListSummary>(fetcher, { defaults: { sort: ['code'] } })
  const listName = useLabels(referenceAdminApi.listsPage, (list.data?.items ?? []).map((x) => x.parentListCode ?? ''), (x) => x.code, (x) => l(x.name))
  const [draft, setDraft] = useState<{ code: string; name: L; description: L; parentListCode: string }>()
  const [busy, setBusy] = useState(false)
  const [saveError, setSaveError] = useState<unknown>()
  const [submitted, setSubmitted] = useState(false)

  const create = async () => {
    if (!draft) return
    setSubmitted(true)
    if (!CODE.test(draft.code)) return
    setBusy(true)
    setSaveError(undefined)
    try {
      const hasDescription = Object.values(draft.description).some((v) => v.trim())
      await referenceAdminApi.saveList(draft.code, { name: draft.name, description: hasDescription ? draft.description : null, parentListCode: draft.parentListCode || null })
      toast.success(t('toast.saved'))
      navigate(`/reference/${draft.code}`)
    } catch (err) {
      setSaveError(err)
    } finally {
      setBusy(false)
    }
  }

  return (
    <Page>
      <PageHeader
        title={t('refData.title')}
        description={t('refData.lead')}
        actions={
          <Button onClick={() => { setSubmitted(false); setSaveError(undefined); setDraft({ code: '', name: emptyL(), description: emptyL(), parentListCode: '' }) }}>
            <PlusIcon aria-hidden="true" />
            {t('refData.newList')}
          </Button>
        }
      />
      <DataTable
        id="reference-lists"
        list={list}
        caption={t('refData.title')}
        columns={[
          {
            id: 'code',
            header: t('refData.listName'),
            sortable: true,
            cell: (x: ReferenceListSummary) => <NameCell to={`/reference/${x.code}`} name={l(x.name) || x.code} secondary={x.description ? l(x.description) : <span dir="ltr" className="font-mono">{x.code}</span>} />,
          },
          { id: 'parentListCode', header: t('refData.parentList'), hideBelow: 'md', cell: (x: ReferenceListSummary) => <span className="text-muted-foreground">{x.parentListCode ? listName(x.parentListCode) : t('common.noValue')}</span> },
          { id: 'itemCount', header: t('refData.items'), sortable: true, numeric: true, cell: (x: ReferenceListSummary) => formatNumber(x.itemCount) },
        ]}
        rowKey={(x) => x.code}
        empty={{ icon: ListBulletsIcon, title: t('refData.noLists') }}
      />

      <Dialog open={!!draft} onOpenChange={(open) => !open && setDraft(undefined)}>
        <DialogContent>
          <DialogHeader>
            <DialogTitle>{t('refData.newList')}</DialogTitle>
            <DialogDescription>{t('refData.newListLead')}</DialogDescription>
          </DialogHeader>
          {draft && (
            <div className="flex flex-col gap-4">
              <ProblemAlert error={saveError} />
              <TextInput id="list-code" label={t('refData.listCode')} hint={`${t('refData.listCodeHint')} ${t('refData2.codeUse')}`} isRequired dir="ltr" value={draft.code}
                error={submitted && !CODE.test(draft.code) ? t('refData.listCodeHint') : undefined}
                onChange={(code) => setDraft({ ...draft, code: code.toLowerCase().replace(/[^a-z0-9-]/g, '') })} />
              <LField id="list-name" label={t('refData.listName')} isRequired showErrors={submitted} value={draft.name} onChange={(name) => setDraft({ ...draft, name })} />
              <LField id="list-description" label={t('refData.listDescription')} multiline value={draft.description} onChange={(description) => setDraft({ ...draft, description })} />
              <ServerCombobox<ReferenceListSummary>
                id="list-parent"
                label={t('refData.parentList')}
                hint={t('refData.parentListHint')}
                value={draft.parentListCode || null}
                onChange={(v) => setDraft({ ...draft, parentListCode: v ?? '' })}
                fetcher={referenceAdminApi.listsPage}
                valueOf={(x) => x.code}
                labelOf={(x) => l(x.name) || x.code}
                detailOf={(x) => x.code}
                placeholder={t('refData.noParent')}
                allowClear
              />
            </div>
          )}
          <DialogFooter>
            <Button variant="outline" onClick={() => setDraft(undefined)} disabled={busy}>{t('common.cancel')}</Button>
            <Button onClick={() => void create()} disabled={busy}>{busy && <Spinner />}{t('common.save')}</Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>
    </Page>
  )
}
