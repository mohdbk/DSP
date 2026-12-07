import { catalogAdminApi, fetchList, useLocale, useServerList, type ListQuery, type Topic, type TopicInput } from '@/shared'
import { PencilSimpleIcon, PlusIcon, TagIcon } from '@phosphor-icons/react'
import { useCallback, useState } from 'react'
import { toast } from 'sonner'
import { P } from '@/access/permissions'
import { useAccess } from '@/access/useAccess'
import { DataTable } from '@/components/app/DataTable'
import { Page, PageHeader } from '@/components/app/Page'
import { ProblemAlert } from '@/components/app/ProblemAlert'
import { Spinner } from '@/components/app/Spinner'
import { LField, TextInput } from '@/components/fields'
import { useEmptyL } from '@/components/useEmptyL'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'

export default function Topics() {
  const { t, l, formatNumber } = useLocale()
  const { has } = useAccess()
  const emptyL = useEmptyL()
  const fetcher = useCallback((query: ListQuery, signal: AbortSignal) => fetchList<Topic>('/catalog/admin/topics', query, signal), [])
  const list = useServerList<Topic>(fetcher, { defaults: { sort: ['order'] } })
  const reload = list.reload
  const [editing, setEditing] = useState<{ original?: Topic; value: TopicInput }>()
  const [busy, setBusy] = useState(false)
  const [saveError, setSaveError] = useState<unknown>()
  const [submitted, setSubmitted] = useState(false)
  const canEdit = has(P.catalogEdit)

  const open = (next: { original?: Topic; value: TopicInput }) => {
    setEditing(next)
    setSaveError(undefined)
    setSubmitted(false)
  }

  const save = async () => {
    if (!editing) return
    setSubmitted(true)
    setBusy(true)
    setSaveError(undefined)
    try {
      if (editing.original) await catalogAdminApi.updateTopic(editing.original.slug, editing.value)
      else await catalogAdminApi.createTopic(editing.value)
      toast.success(t('toast.saved'))
      setEditing(undefined)
      reload()
    } catch (err) {
      setSaveError(err)
    } finally {
      setBusy(false)
    }
  }

  const edit = (tp: Topic) => open({ original: tp, value: { slug: tp.slug, name: tp.name, icon: tp.icon, order: tp.order } })
  const title = editing?.original ? t('catalog.editTopic') : t('catalog.newTopic')
  return (
    <Page>
      <PageHeader
        title={t('catalog.topicsTitle')}
        description={t('catalog.topicsLead')}
        actions={
          canEdit && (
            <Button onClick={() => open({ value: { slug: '', name: emptyL(), icon: '', order: (list.data?.totalCount ?? 0) + 1 } })}>
              <PlusIcon aria-hidden="true" />
              {t('catalog.newTopic')}
            </Button>
          )
        }
      />
      <DataTable
        id="topics"
        list={list}
        caption={t('catalog.topicsTitle')}
        columns={[
          {
            id: 'name',
            header: t('catalog.name'),
            sortable: true,
            cell: (tp: Topic) => (
              <div className="min-w-0">
                <Button variant="link" className="h-auto p-0 font-medium text-foreground" disabled={!canEdit} onClick={() => edit(tp)}>
                  {l(tp.name)}
                </Button>
                <span dir="ltr" className="block font-mono text-xs text-muted-foreground">
                  {tp.slug}
                </span>
              </div>
            ),
          },
          { id: 'icon', header: t('catalog.icon'), hideBelow: 'md', cell: (tp: Topic) => <span dir="ltr" className="text-muted-foreground">{tp.icon || t('common.noValue')}</span> },
          { id: 'order', header: t('catalog.order'), sortable: true, numeric: true, cell: (tp: Topic) => formatNumber(tp.order) },
          { id: 'serviceCount', header: t('catalog.services'), sortable: true, numeric: true, cell: (tp: Topic) => formatNumber(tp.serviceCount) },
        ]}
        rowKey={(tp) => tp.slug}
        filters={[{ field: 'hasServices', label: t('catalog.services'), kind: 'boolean' }]}
        rowActions={canEdit ? (tp) => [{ label: t('common.edit'), icon: PencilSimpleIcon, onSelect: () => edit(tp) }] : undefined}
        empty={{ icon: TagIcon, title: t('catalog.noTopics') }}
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
                <DialogTitle>{title}</DialogTitle>
                <DialogDescription>{t('catalog.topicsLead')}</DialogDescription>
              </DialogHeader>
              <ProblemAlert error={saveError} className="my-0" />
              <TextInput id="topic-slug" label={t('catalog.slug')} isRequired isReadonly={!!editing.original} dir="ltr" value={editing.value.slug} onChange={(slug) => setEditing({ ...editing, value: { ...editing.value, slug: slug.toLowerCase().replace(/[^a-z0-9-]/g, '-') } })} />
              <LField id="topic-name" label={t('catalog.name')} isRequired showErrors={submitted} value={editing.value.name} onChange={(name) => setEditing({ ...editing, value: { ...editing.value, name } })} />
              <div className="grid gap-4 sm:grid-cols-2">
                <TextInput id="topic-icon" label={t('catalog.icon')} dir="ltr" value={editing.value.icon ?? ''} onChange={(icon) => setEditing({ ...editing, value: { ...editing.value, icon } })} />
                <TextInput id="topic-order" label={t('catalog.order')} type="number" isRequired value={String(editing.value.order)} onChange={(v) => setEditing({ ...editing, value: { ...editing.value, order: Number(v) || 0 } })} />
              </div>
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
