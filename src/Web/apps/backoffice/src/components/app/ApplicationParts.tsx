import { FINAL_STATUSES, apiFetch, documentsApi, useLocale, type DocumentInfo, type HistoryEntry } from '@/shared'
import { DownloadSimpleIcon, EyeIcon, FileIcon, FilePdfIcon, FileImageIcon } from '@phosphor-icons/react'
import { useEffect, useState } from 'react'
import { toast } from 'sonner'
import { Button } from '@/components/ui/button'
import { Tooltip, TooltipContent, TooltipTrigger } from '@/components/ui/tooltip'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { formatBytes } from '@/lib/format'
import { problemText } from './problem'
import { Spinner } from './Spinner'
import { Timeline } from './Timeline'


/** Status history as a vertical timeline (oldest first). `actorLabel` turns sign-in ids into names ("System", the applicant…). */
export function StatusTimeline({ history, showChangedBy, actorLabel }: { history: HistoryEntry[]; showChangedBy?: boolean; actorLabel?: (by: string) => string }) {
  const { t, formatDateTime } = useLocale()
  const sorted = [...history].sort((a, b) => a.at.localeCompare(b.at))
  return (
    <Timeline
      entries={sorted.map((h, i) => {
        const last = i === sorted.length - 1
        return {
          key: `${h.status}-${h.at}-${i}`,
          title: t(`status.${h.status}`, { defaultValue: h.status }),
          marker: last && !FINAL_STATUSES.has(h.status) ? 'current' : 'done',
          meta: (
            <>
              {formatDateTime(h.at)}
              {showChangedBy && h.changedBy && <> · {actorLabel ? actorLabel(h.changedBy) : h.changedBy}</>}
            </>
          ),
          body: h.note ? <p className="rounded-md bg-muted px-2 py-1 text-sm">{h.note}</p> : undefined,
        }
      })}
    />
  )
}

const iconFor = (contentType: string) => (contentType.includes('pdf') ? FilePdfIcon : contentType.startsWith('image/') ? FileImageIcon : FileIcon)

const canPreview = (contentType: string) => contentType.includes('pdf') || contentType.startsWith('image/')

/** In-page preview of a PDF or image, fetched with the bearer token into a blob URL. */
function DocumentPreview({ doc, onClose }: { doc: DocumentInfo | undefined; onClose: () => void }) {
  const { t, l } = useLocale()
  const [state, setState] = useState<{
    id: string
    url?: string
    error?: unknown
  }>()
  const current = doc && state?.id === doc.id ? state : undefined

  useEffect(() => {
    if (!doc) return
    let url: string | undefined
    let cancelled = false
    apiFetch(`/documents/${encodeURIComponent(doc.id)}/content`)
      .then((res) => res.blob())
      .then((blob) => {
        url = URL.createObjectURL(blob)
        if (!cancelled) setState({ id: doc.id, url })
      })
      .catch((error: unknown) => !cancelled && setState({ id: doc.id, error }))
    return () => {
      cancelled = true
      if (url) URL.revokeObjectURL(url)
    }
  }, [doc])

  const title = doc ? l(doc.documentTypeName) || doc.documentType : ''
  return (
    <Dialog open={!!doc} onOpenChange={(open) => !open && onClose()}>
      <DialogContent className="flex max-h-(--dialog-max-h) flex-col sm:max-w-4xl">
        <DialogHeader>
          <DialogTitle>{title}</DialogTitle>
          <DialogDescription dir="auto">{doc?.fileName}</DialogDescription>
        </DialogHeader>
        <div className="flex min-h-96 flex-1 items-center justify-center overflow-hidden rounded-lg border bg-muted">
          {current?.error ? (
            <p className="p-6 text-sm text-destructive">{problemText(current.error, t('common.errorTitle'))}</p>
          ) : !current?.url ? (
            <Spinner />
          ) : doc?.contentType?.startsWith('image/') ? (
            <img src={current.url} alt={title} className="max-h-[70svh] max-w-full object-contain" />
          ) : (
            <iframe src={current.url} title={title} className="h-[70svh] w-full bg-card" />
          )}
        </div>
        <DialogFooter>
          <Button variant="outline" onClick={onClose}>
            {t('common.close')}
          </Button>
          {doc && (
            <Button onClick={() => void documentsApi.download(doc).catch((err: unknown) => toast.error(problemText(err, t('common.errorTitle'))))}>
              <DownloadSimpleIcon aria-hidden="true" />
              {t('common.download')}
            </Button>
          )}
        </DialogFooter>
      </DialogContent>
    </Dialog>
  )
}

/** Uploaded documents with in-page preview (PDF, images) and authenticated download (blob URL). */
export function DocumentsList({ documents }: { documents: DocumentInfo[] }) {
  const { t, l, formatDateTime, locale } = useLocale()
  const [busy, setBusy] = useState<string>()
  const [preview, setPreview] = useState<DocumentInfo>()
  return (
    <>
      <ul className="divide-y">
        {documents.map((d) => {
          const DocIcon = iconFor(d.contentType ?? '')
          const name = l(d.documentTypeName) || d.documentType
          return (
            <li key={d.id} className="flex items-center gap-3 py-3 first:pt-0 last:pb-0">
              <span className="flex size-9 shrink-0 items-center justify-center rounded-lg bg-brand-soft text-brand-soft-foreground">
                <DocIcon className="size-5" aria-hidden="true" />
              </span>
              <div className="min-w-0 flex-1">
                <p className="text-sm font-medium">{name}</p>
                <p className="truncate text-xs text-muted-foreground" title={d.fileName}>
                  <span dir="auto">{d.fileName}</span> · {formatBytes(d.size, locale)} · {formatDateTime(d.uploadedAt)}
                </p>
              </div>
              <div className="flex gap-1">
                {canPreview(d.contentType ?? '') && (
                  <Tooltip>
                    <TooltipTrigger asChild>
                      <Button variant="ghost" size="icon-sm" aria-label={`${t('apps.previewDocument')}: ${name}`} onClick={() => setPreview(d)}>
                        <EyeIcon aria-hidden="true" />
                      </Button>
                    </TooltipTrigger>
                    <TooltipContent>{t('apps.previewDocument')}</TooltipContent>
                  </Tooltip>
                )}
                <Tooltip>
                  <TooltipTrigger asChild>
                    <Button
                      variant="outline"
                      size="icon-sm"
                      disabled={busy === d.id}
                      aria-label={`${t('common.download')}: ${name}`}
                      onClick={async () => {
                        setBusy(d.id)
                        try {
                          await documentsApi.download(d)
                        } catch (err) {
                          toast.error(problemText(err, t('common.errorTitle')))
                        } finally {
                          setBusy(undefined)
                        }
                      }}
                    >
                      {busy === d.id ? <Spinner /> : <DownloadSimpleIcon aria-hidden="true" />}
                    </Button>
                  </TooltipTrigger>
                  <TooltipContent>{t('common.download')}</TooltipContent>
                </Tooltip>
              </div>
            </li>
          )
        })}
      </ul>
      <DocumentPreview doc={preview} onClose={() => setPreview(undefined)} />
    </>
  )
}
