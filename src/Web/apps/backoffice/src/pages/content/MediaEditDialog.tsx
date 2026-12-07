import { UploadSimpleIcon } from '@phosphor-icons/react'
import { useRef, useState } from 'react'
import { useAuth } from 'react-oidc-context'
import { toast } from 'sonner'
import { formatBytes } from '@/lib/format'
import { ProblemAlert } from '@/components/app/ProblemAlert'
import { Spinner } from '@/components/app/Spinner'
import { TextInput } from '@/components/fields'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { Progress } from '@/components/ui/progress'
import { problemFieldErrors, useLocale } from '@/shared'
import { IMAGE_TYPES, MAX_IMAGE_BYTES, MAX_VIDEO_BYTES, VIDEO_TYPES, contentApi, uploadMedia, type Media } from './contentApi'

const extensionOf = (name: string) => (name.lastIndexOf('.') > 0 ? name.slice(name.lastIndexOf('.')) : '')
const baseOf = (name: string) => name.slice(0, name.length - extensionOf(name).length)

/**
 * Edits a media file: rename it, or replace it with a new file of the same kind. Replacing keeps the file's id, so every
 * slide that uses it shows the new file without being edited.
 */
export function MediaEditDialog({ media, onClose, onSaved }: { media: Media; onClose: () => void; onSaved: (m: Media) => void }) {
  const { t, locale } = useLocale()
  const auth = useAuth()
  const fileRef = useRef<HTMLInputElement>(null)
  const [name, setName] = useState(baseOf(media.fileName))
  const [file, setFile] = useState<File>()
  const [percent, setPercent] = useState<number>()
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<unknown>()
  const controller = useRef<AbortController>(undefined)
  const types = media.kind === 'video' ? VIDEO_TYPES : IMAGE_TYPES
  const max = media.kind === 'video' ? MAX_VIDEO_BYTES : MAX_IMAGE_BYTES
  const fieldErrors = problemFieldErrors(error)
  const fileError = file && !types.includes(file.type) ? t('content.replaceKind') : file && file.size > max ? t('content.tooLarge', { file: file.name, max: formatBytes(max, locale) }) : fieldErrors.file
  // A replacement brings its own name and extension; renaming then applies to the new file.
  const extension = extensionOf(file?.name ?? media.fileName)

  const save = async () => {
    if (fileError && file) return
    setBusy(true)
    setError(undefined)
    try {
      let saved = media
      if (file) {
        controller.current = new AbortController()
        setPercent(0)
        saved = await uploadMedia(file, auth.user?.access_token, setPercent, controller.current.signal, media.id)
      }
      const wanted = name.trim()
      if (wanted && wanted !== baseOf(saved.fileName)) saved = await contentApi.renameMedia(media.id, wanted + extension)
      toast.success(file ? t('content.replacedToast', { file: saved.fileName }) : t('toast.saved', { name: saved.fileName }))
      onSaved(saved)
    } catch (err) {
      if (!(err instanceof DOMException && err.name === 'AbortError')) setError(err)
    } finally {
      setBusy(false)
      setPercent(undefined)
    }
  }

  return (
    <Dialog
      open
      onOpenChange={(o) => {
        if (o) return
        controller.current?.abort()
        onClose()
      }}
    >
      <DialogContent className="sm:max-w-lg">
        <form noValidate
          className="flex flex-col gap-4"
          onSubmit={(e) => {
            e.preventDefault()
            void save()
          }}
        >
          <DialogHeader>
            <DialogTitle>{t('content.editMedia')}</DialogTitle>
            <DialogDescription>{t('content.editMediaLead')}</DialogDescription>
          </DialogHeader>
          <ProblemAlert error={fieldErrors.fileName || fieldErrors.file ? undefined : error} className="my-0" />

          <div className="overflow-hidden rounded-lg border bg-muted">
            {media.kind === 'image' ? (
              <img src={media.url} alt="" className="mx-auto max-h-56 w-auto object-contain" />
            ) : (
              <video src={media.url} className="mx-auto max-h-56 w-auto object-contain" muted controls preload="metadata" />
            )}
          </div>

          <div className="flex items-end gap-2">
            <TextInput id="media-name" label={t('content.fileName')} isRequired dir="ltr" value={name} onChange={setName} error={fieldErrors.fileName} className="flex-1" />
            <span className="pb-2 font-mono text-sm text-muted-foreground" dir="ltr">
              {extension}
            </span>
          </div>

          <div className="flex flex-col gap-2">
            <span className="text-sm font-medium">{t('content.replaceFile')}</span>
            <p className="text-xs text-muted-foreground">{t(media.kind === 'video' ? 'content.replaceVideoHint' : 'content.replaceImageHint', { max: formatBytes(max, locale) })}</p>
            <input
              ref={fileRef}
              type="file"
              accept={types.join(',')}
              className="sr-only"
              id="media-replace"
              onChange={(e) => {
                const next = e.target.files?.[0]
                setFile(next)
                if (next) setName(baseOf(next.name))
              }}
            />
            <div className="flex flex-wrap items-center gap-2">
              <Button type="button" variant="outline" size="sm" onClick={() => fileRef.current?.click()} disabled={busy}>
                <UploadSimpleIcon aria-hidden="true" />
                {t('content.chooseFile')}
              </Button>
              {file && (
                <span className="truncate text-sm" dir="ltr">
                  {file.name} · {formatBytes(file.size, locale)}
                </span>
              )}
            </div>
            {fileError && <p className="text-sm text-destructive">{fileError}</p>}
            {percent !== undefined && <Progress value={percent} aria-label={t('content.uploading', { file: file?.name ?? '', percent })} />}
          </div>

          <DialogFooter>
            <Button type="button" variant="outline" onClick={onClose}>
              {t('common.cancel')}
            </Button>
            <Button type="submit" disabled={busy || (!!file && !!fileError)}>
              {busy && <Spinner />}
              {t('common.save')}
            </Button>
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  )
}
