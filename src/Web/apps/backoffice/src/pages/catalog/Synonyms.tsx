import { apiJson, fetchList, useLocale, useServerList, type ListQuery } from '@/shared'
import { MagnifyingGlassPlusIcon, PencilSimpleIcon, PlusIcon, TrashIcon, XIcon } from '@phosphor-icons/react'
import { useCallback, useState } from 'react'
import { toast } from 'sonner'
import { P } from '@/access/permissions'
import { useAccess } from '@/access/useAccess'
import { ConfirmDialog } from '@/components/app/ConfirmDialog'
import { DataTable } from '@/components/app/DataTable'
import { Page, PageHeader } from '@/components/app/Page'
import { problemText } from '@/components/app/problem'
import { ProblemAlert } from '@/components/app/ProblemAlert'
import { Spinner } from '@/components/app/Spinner'
import { TextInput } from '@/components/fields'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'

interface Synonym {
  term: string
  alternatives: string[]
  updatedAt?: string
  updatedBy?: string
}

const base = '/catalog/admin/synonyms'
const enc = encodeURIComponent

/** Search synonyms: a citizen typing an alternative ("trade mark", "licence") also finds services matching the term. */
export default function Synonyms() {
  const { t, formatDateTime } = useLocale()
  const { has } = useAccess()
  const canEdit = has(P.catalogEdit)
  const fetcher = useCallback((query: ListQuery, signal: AbortSignal) => fetchList<Synonym>(base, query, signal), [])
  const list = useServerList<Synonym>(fetcher, { defaults: { sort: ['term'] } })
  const [editing, setEditing] = useState<{ isNew: boolean; term: string; alternatives: string[]; draft: string }>()
  const [removing, setRemoving] = useState<Synonym>()
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<unknown>()

  const save = async () => {
    if (!editing) return
    const alternatives = [...new Set([...editing.alternatives, editing.draft].map((a) => a.trim()).filter(Boolean))]
    setBusy(true)
    setError(undefined)
    try {
      await apiJson(`${base}/${enc(editing.term.trim())}`, { method: 'PUT', body: { alternatives } })
      toast.success(t('toast.saved'))
      setEditing(undefined)
      list.reload()
    } catch (err) {
      setError(err)
    } finally {
      setBusy(false)
    }
  }
  const remove = async () => {
    if (!removing) return
    setBusy(true)
    try {
      await apiJson(`${base}/${enc(removing.term)}`, { method: 'DELETE' })
      toast.success(t('toast.deleted', { name: removing.term }))
      list.reload()
    } catch (err) {
      toast.error(problemText(err, t('common.errorTitle')))
    } finally {
      setBusy(false)
      setRemoving(undefined)
    }
  }
  const open = (s?: Synonym) => {
    setError(undefined)
    setEditing(s ? { isNew: false, term: s.term, alternatives: s.alternatives, draft: '' } : { isNew: true, term: '', alternatives: [], draft: '' })
  }
  const add = canEdit && (
    <Button onClick={() => open()}>
      <PlusIcon aria-hidden="true" />
      {t('synonyms.add')}
    </Button>
  )

  return (
    <Page>
      <PageHeader title={t('synonyms.title')} description={t('synonyms.lead')} actions={add} />
      <DataTable
        id="synonyms"
        list={list}
        caption={t('synonyms.title')}
        columns={[
          { id: 'term', header: t('synonyms.term'), sortable: true, cell: (s: Synonym) => <span className="font-medium">{s.term}</span> },
          {
            id: 'alternatives',
            header: t('synonyms.alternatives'),
            className: 'whitespace-normal',
            cell: (s: Synonym) => (
              <span className="flex flex-wrap gap-1">
                {s.alternatives.map((a) => (
                  <Badge key={a} variant="secondary" className="font-normal">
                    {a}
                  </Badge>
                ))}
              </span>
            ),
          },
          { id: 'updatedAt', header: t('synonyms.updated'), sortable: true, hideBelow: 'md', cell: (s: Synonym) => <span className="text-xs text-muted-foreground">{s.updatedAt ? `${formatDateTime(s.updatedAt)}${s.updatedBy ? ` · ${s.updatedBy}` : ''}` : t('common.noValue')}</span> },
        ]}
        rowKey={(s) => s.term}
        rowActions={
          canEdit
            ? (s) => [
                { label: t('common.edit'), icon: PencilSimpleIcon, onSelect: () => open(s) },
                { label: t('common.remove'), icon: TrashIcon, destructive: true, separatorBefore: true, onSelect: () => setRemoving(s) },
              ]
            : undefined
        }
        empty={{ icon: MagnifyingGlassPlusIcon, title: t('synonyms.empty'), description: t('synonyms.emptyHint'), action: add || undefined }}
      />
      <Dialog open={!!editing} onOpenChange={(o) => !o && !busy && setEditing(undefined)}>
        <DialogContent>
          {editing && (
            <form noValidate
              className="flex flex-col gap-4"
              onSubmit={(e) => {
                e.preventDefault()
                void save()
              }}
            >
              <DialogHeader>
                <DialogTitle>{editing.isNew ? t('synonyms.add') : t('synonyms.editTitle', { term: editing.term })}</DialogTitle>
                <DialogDescription>{t('synonyms.dialogLead')}</DialogDescription>
              </DialogHeader>
              <ProblemAlert error={error} className="my-0" />
              {editing.isNew && <TextInput id="syn-term" label={t('synonyms.term')} hint={t('synonyms.termHint')} isRequired value={editing.term} onChange={(term) => setEditing({ ...editing, term })} />}
              <div className="flex flex-col gap-2">
                <TextInput
                  id="syn-alt"
                  label={t('synonyms.alternatives')}
                  hint={t('synonyms.alternativesHint')}
                  value={editing.draft}
                  onChange={(draft) => {
                    // A comma ends an alternative.
                    if (draft.includes(',')) {
                      const parts = draft.split(',')
                      setEditing({ ...editing, alternatives: [...new Set([...editing.alternatives, ...parts.slice(0, -1).map((p) => p.trim()).filter(Boolean)])], draft: parts.at(-1) ?? '' })
                    } else setEditing({ ...editing, draft })
                  }}
                />
                {editing.alternatives.length > 0 && (
                  <ul className="flex flex-wrap gap-1.5">
                    {editing.alternatives.map((a) => (
                      <li key={a}>
                        <span className="inline-flex items-center gap-1 rounded-md border bg-muted/50 py-0.5 ps-2 pe-0.5 text-sm">
                          {a}
                          <Button type="button" variant="ghost" size="icon-sm" className="size-6" aria-label={t('combobox.remove', { name: a })} onClick={() => setEditing({ ...editing, alternatives: editing.alternatives.filter((x) => x !== a) })}>
                            <XIcon className="size-3" aria-hidden="true" />
                          </Button>
                        </span>
                      </li>
                    ))}
                  </ul>
                )}
              </div>
              <DialogFooter>
                <Button type="button" variant="outline" onClick={() => setEditing(undefined)} disabled={busy}>
                  {t('common.cancel')}
                </Button>
                <Button type="submit" disabled={busy || !editing.term.trim() || (editing.alternatives.length === 0 && !editing.draft.trim())}>
                  {busy && <Spinner />}
                  {t('common.save')}
                </Button>
              </DialogFooter>
            </form>
          )}
        </DialogContent>
      </Dialog>
      <ConfirmDialog
        open={!!removing}
        onOpenChange={(o) => !o && setRemoving(undefined)}
        title={t('synonyms.removeTitle')}
        description={t('synonyms.removeConfirm', { term: removing?.term ?? '' })}
        confirmLabel={t('common.remove')}
        destructive
        busy={busy}
        onConfirm={() => void remove()}
      />
    </Page>
  )
}
