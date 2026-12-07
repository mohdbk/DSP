import { FileVideoIcon, ImagesIcon, PencilSimpleIcon, TrashIcon } from '@phosphor-icons/react'
import { useCallback, useState } from 'react'
import { toast } from 'sonner'
import { formatBytes } from '@/lib/format'
import { ConfirmDialog } from '@/components/app/ConfirmDialog'
import { DataTable, type FilterDef } from '@/components/app/DataTable'
import { problemText } from '@/components/app/problem'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { ApiError, useLocale, useServerList, type ListQuery } from '@/shared'
import { contentApi, type Media } from './contentApi'
import { MediaEditDialog } from './MediaEditDialog'

/**
 * Uploaded media (GET /api/content/admin/media) as a server list shown as cards: search by file name, filter by kind,
 * sort and page like every other list. Delete is refused (409) while a slide uses the file.
 */
export function MediaLibrary({ canEdit, onChanged, refreshKey }: { canEdit: boolean; onChanged: () => void; refreshKey?: number }) {
  const { t, locale, formatDateTime } = useLocale()
  const fetcher = useCallback((query: ListQuery, signal: AbortSignal) => contentApi.mediaList(query, signal), [])
  const list = useServerList<Media>(fetcher, { prefix: 'media.', key: String(refreshKey ?? 0), defaults: { sort: ['-uploadedAt'], pageSize: 20, facets: ['kind'] } })
  const [deleting, setDeleting] = useState<Media>()
  const [editing, setEditing] = useState<Media>()
  const [busy, setBusy] = useState(false)

  const remove = async () => {
    if (!deleting) return
    setBusy(true)
    try {
      await contentApi.deleteMedia(deleting.id)
      toast.success(t('toast.deleted', { name: deleting.fileName }))
      list.reload()
      onChanged()
    } catch (err) {
      toast.error(err instanceof ApiError && err.status === 409 ? t('content.mediaInUse', { file: deleting.fileName }) : problemText(err, t('common.errorTitle')))
    } finally {
      setBusy(false)
      setDeleting(undefined)
    }
  }

  const filters: FilterDef[] = [
    {
      field: 'kind',
      label: t('content.mediaKind'),
      kind: 'select',
      facet: true,
      options: [
        { value: 'image', label: t('content.kindImage') },
        { value: 'video', label: t('content.kindVideo') },
      ],
    },
  ]

  return (
    <>
      <DataTable<Media>
        id="media"
        list={list}
        caption={t('content.mediaCaption')}
        columns={[]}
        rowKey={(m) => m.id}
        searchLabel={t('content.searchMedia')}
        filters={filters}
        empty={{ icon: ImagesIcon, title: t('content.noMedia'), description: t('content.noMediaHint') }}
        sortOptions={[
          { value: '-uploadedAt', label: t('content.sortNewest') },
          { value: 'uploadedAt', label: t('content.sortOldest') },
          { value: 'fileName', label: t('content.sortName') },
          { value: '-size', label: t('content.sortLargest') },
        ]}
        grid={(media) => (
        <ul className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
          {media.map((m) => (
            <li key={m.id} className="flex flex-col overflow-hidden rounded-xl border bg-card shadow-xs">
              <div className="relative aspect-video overflow-hidden bg-muted">
                {m.kind === 'image' ? (
                  <img src={m.url} alt="" className="absolute inset-0 size-full object-contain" loading="lazy" />
                ) : (
                  <video src={m.url} className="absolute inset-0 size-full object-contain" muted preload="metadata" aria-hidden="true" />
                )}
              </div>
              <div className="flex flex-1 items-start gap-2 p-3">
                <div className="min-w-0 flex-1 space-y-1">
                  <p className="truncate text-sm font-medium" dir="ltr" title={m.fileName}>
                    {m.fileName}
                  </p>
                  <p className="flex flex-wrap items-center gap-1 text-xs text-muted-foreground">
                    <Badge variant={m.kind === 'video' ? 'purple' : 'seablue'}>
                      {m.kind === 'video' && <FileVideoIcon aria-hidden="true" />}
                      {m.kind === 'video' ? t('content.kindVideo') : t('content.kindImage')}
                    </Badge>
                    {formatBytes(m.size, locale)}
                  </p>
                  <p className="text-xs text-muted-foreground">{formatDateTime(m.uploadedAt)}</p>
                </div>
                {canEdit && (
                  <div className="flex shrink-0 flex-col gap-1">
                  <Button variant="ghost" size="icon-sm" aria-label={t('content.editMediaLabel', { file: m.fileName })} onClick={() => setEditing(m)}>
                    <PencilSimpleIcon aria-hidden="true" />
                  </Button>
                  <Button variant="ghost" size="icon-sm" className="text-destructive hover:bg-destructive/10 hover:text-destructive" aria-label={t('content.removeMedia', { file: m.fileName })} onClick={() => setDeleting(m)}>
                    <TrashIcon aria-hidden="true" />
                  </Button>
                  </div>
                )}
              </div>
            </li>
          ))}
        </ul>
        )}
      />
      {editing && (
        <MediaEditDialog
          media={editing}
          onClose={() => setEditing(undefined)}
          onSaved={() => {
            setEditing(undefined)
            list.reload()
            onChanged()
          }}
        />
      )}
      <ConfirmDialog
        open={!!deleting}
        onOpenChange={(o) => !o && setDeleting(undefined)}
        title={t('content.deleteMedia')}
        description={t('content.deleteMediaConfirm', { file: deleting?.fileName ?? '' })}
        confirmLabel={t('common.remove')}
        destructive
        busy={busy}
        onConfirm={() => void remove()}
      />
    </>
  )
}
