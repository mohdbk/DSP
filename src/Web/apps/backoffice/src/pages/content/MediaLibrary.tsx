import { FileVideoIcon, ImagesIcon, TrashIcon } from '@phosphor-icons/react'
import { useState } from 'react'
import { toast } from 'sonner'
import { formatBytes } from '@/lib/format'
import { ConfirmDialog } from '@/components/app/ConfirmDialog'
import { CardsSkeleton, EmptyState } from '@/components/app/Page'
import { problemText } from '@/components/app/problem'
import { ProblemAlert } from '@/components/app/ProblemAlert'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { ApiError, useLocale } from '@/shared'
import { contentApi, type Media } from './contentApi'

/** Uploaded media (GET /api/content/admin/media); delete is refused (409) while a slide uses the file. */
export function MediaLibrary({ media, loading, error, canEdit, onChanged }: { media: Media[]; loading: boolean; error: unknown; canEdit: boolean; onChanged: () => void }) {
  const { t, locale, formatDateTime } = useLocale()
  const [deleting, setDeleting] = useState<Media>()
  const [busy, setBusy] = useState(false)

  const remove = async () => {
    if (!deleting) return
    setBusy(true)
    try {
      await contentApi.deleteMedia(deleting.id)
      toast.success(t('toast.deleted', { name: deleting.fileName }))
      onChanged()
    } catch (err) {
      toast.error(err instanceof ApiError && err.status === 409 ? t('content.mediaInUse', { file: deleting.fileName }) : problemText(err, t('common.errorTitle')))
    } finally {
      setBusy(false)
      setDeleting(undefined)
    }
  }

  if (loading) return <CardsSkeleton count={4} />
  return (
    <div className="flex flex-col gap-4">
      <ProblemAlert error={error} />
      {media.length === 0 ? (
        <EmptyState icon={ImagesIcon} title={t('content.noMedia')} description={t('content.noMediaHint')} />
      ) : (
        <ul className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
          {media.map((m) => (
            <li key={m.id} className="flex flex-col overflow-hidden rounded-xl border bg-card shadow-xs">
              <div className="relative aspect-video overflow-hidden bg-muted">
                {m.kind === 'image' ? (
                  <img src={m.url} alt="" className="absolute inset-0 size-full object-cover" loading="lazy" />
                ) : (
                  <video src={m.url} className="absolute inset-0 size-full object-cover" muted preload="metadata" aria-hidden="true" />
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
                  <Button variant="ghost" size="icon-sm" className="text-destructive hover:bg-destructive/10 hover:text-destructive" aria-label={t('content.removeMedia', { file: m.fileName })} onClick={() => setDeleting(m)}>
                    <TrashIcon aria-hidden="true" />
                  </Button>
                )}
              </div>
            </li>
          ))}
        </ul>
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
    </div>
  )
}
