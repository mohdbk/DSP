import { FileVideoIcon, ImageIcon, TrashIcon, UploadSimpleIcon, WarningCircleIcon, XIcon } from '@phosphor-icons/react'
import { useRef, useState } from 'react'
import { useAuth } from 'react-oidc-context'
import { toast } from 'sonner'
import { formatBytes } from '@/lib/format'
import { problemText } from '@/components/app/problem'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { Progress } from '@/components/ui/progress'
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select'
import { useLocale } from '@/shared'
import { IMAGE_TYPES, MAX_IMAGE_BYTES, MAX_VIDEO_BYTES, VIDEO_TYPES, mediaSrc, uploadMedia, type Media, type MediaKind } from './contentApi'

interface Upload {
  key: string
  name: string
  percent: number
  controller: AbortController
}

/**
 * One media slot of a slide: video sources (several, e.g. WebM + MP4), a poster or an image.
 * Upload with progress (POST /api/content/admin/media) or pick an existing file from the library.
 */
export function MediaSlot({
  id,
  label,
  hint,
  kind,
  multiple,
  value,
  onChange,
  library,
  onUploaded,
  error,
  isRequired,
}: {
  id: string
  label: string
  hint?: string
  kind: MediaKind
  multiple?: boolean
  value: string[]
  onChange: (ids: string[]) => void
  library: Media[]
  onUploaded: (media: Media) => void
  error?: string
  isRequired?: boolean
}) {
  const { t, locale } = useLocale()
  const auth = useAuth()
  const fileRef = useRef<HTMLInputElement>(null)
  const [uploads, setUploads] = useState<Upload[]>([])
  const inFlight = useRef(new Set<string>())
  const types = kind === 'video' ? VIDEO_TYPES : IMAGE_TYPES
  const max = kind === 'video' ? MAX_VIDEO_BYTES : MAX_IMAGE_BYTES
  const byId = new Map(library.map((m) => [m.id, m]))
  const choices = library.filter((m) => m.kind === kind && !value.includes(m.id))
  const KindIcon = kind === 'video' ? FileVideoIcon : ImageIcon

  const upload = async (files: FileList | null) => {
    const list = [...(files ?? [])]
    if (fileRef.current) fileRef.current.value = ''
    let next = [...value]
    for (const file of multiple ? list : list.slice(0, 1)) {
      const signature = `${file.name}|${file.size}|${file.lastModified}`
      if (inFlight.current.has(signature)) continue
      if (!types.includes(file.type)) {
        toast.error(t('content.badType', { file: file.name, types: types.map((x) => x.split('/')[1]).join(', ') }))
        continue
      }
      if (file.size > max) {
        toast.error(t('content.tooLarge', { file: file.name, max: formatBytes(max, locale) }))
        continue
      }
      inFlight.current.add(signature)
      const key = `${file.name}-${Date.now()}`
      const controller = new AbortController()
      setUploads((u) => [...u, { key, name: file.name, percent: 0, controller }])
      try {
        const media = await uploadMedia(file, auth.user?.access_token, (percent) => setUploads((u) => u.map((x) => (x.key === key ? { ...x, percent } : x))), controller.signal)
        onUploaded(media)
        next = multiple ? [...next, media.id] : [media.id]
        onChange(next)
        toast.success(t('content.uploaded', { file: file.name }))
      } catch (err) {
        if (!(err instanceof DOMException && err.name === 'AbortError')) toast.error(problemText(err, t('common.errorTitle')))
      } finally {
        setUploads((u) => u.filter((x) => x.key !== key))
        inFlight.current.delete(signature)
      }
    }
  }

  return (
    <div className="flex flex-col gap-2">
      <Label htmlFor={`${id}-file`}>
        {label}
        {!isRequired && <span className="font-normal text-muted-foreground">{t('common.optional')}</span>}
      </Label>
      {hint && <p className="text-xs text-muted-foreground">{hint}</p>}

      {value.length > 0 && (
        <ul className="flex flex-col gap-2">
          {value.map((mid, i) => {
            const m = byId.get(mid)
            return (
              <li key={mid} className="flex items-center gap-3 rounded-lg border bg-background p-2">
                {kind === 'image' ? (
                  <img src={mediaSrc(mid, library)} alt="" className="size-12 shrink-0 rounded-md bg-muted object-contain" />
                ) : (
                  <span className="flex size-12 shrink-0 items-center justify-center rounded-lg bg-brand-soft text-brand-soft-foreground">
                    <KindIcon className="size-6" aria-hidden="true" />
                  </span>
                )}
                <div className="min-w-0 flex-1">
                  <p className="truncate text-sm font-medium" dir="ltr">
                    {m?.fileName ?? mid}
                  </p>
                  <p className="text-xs text-muted-foreground">
                    {m ? `${m.contentType} · ${formatBytes(m.size, locale)}` : t('common.noValue')}
                    {multiple && value.length > 1 && (
                      <Badge variant="outline" className="ms-2">
                        {t('content.sourceOrder', { n: i + 1 })}
                      </Badge>
                    )}
                  </p>
                </div>
                <Button type="button" variant="ghost" size="icon-sm" aria-label={t('content.removeMedia', { file: m?.fileName ?? mid })} onClick={() => onChange(value.filter((x) => x !== mid))}>
                  <TrashIcon aria-hidden="true" />
                </Button>
              </li>
            )
          })}
        </ul>
      )}

      {uploads.map((u) => (
        <div key={u.key} className="flex items-center gap-3 rounded-lg border border-dashed p-2" role="status">
          <UploadSimpleIcon className="size-5 shrink-0 text-primary" aria-hidden="true" />
          <div className="min-w-0 flex-1 space-y-1">
            <p className="truncate text-xs" dir="ltr">
              {u.name}
            </p>
            <Progress value={u.percent} className="h-1.5" aria-label={t('content.uploading', { file: u.name, percent: u.percent })} />
          </div>
          <span className="w-10 text-end text-xs tabular-nums">{u.percent}%</span>
          <Button type="button" variant="ghost" size="icon-sm" aria-label={t('common.cancel')} onClick={() => u.controller.abort()}>
            <XIcon aria-hidden="true" />
          </Button>
        </div>
      ))}

      {(multiple || value.length === 0) && (
        <div className="flex flex-wrap items-center gap-2">
          <Input ref={fileRef} id={`${id}-file`} type="file" accept={types.join(',')} multiple={multiple} className="sr-only" onChange={(e) => void upload(e.target.files)} />
          <Button type="button" variant="outline" size="sm" onClick={() => fileRef.current?.click()}>
            <UploadSimpleIcon aria-hidden="true" />
            {t('content.upload')}
          </Button>
          {choices.length > 0 && (
            <Select value="" onValueChange={(v) => onChange(multiple ? [...value, v] : [v])}>
              <SelectTrigger size="sm" className="w-56" aria-label={t('content.chooseExisting')}>
                <SelectValue placeholder={t('content.chooseExisting')} />
              </SelectTrigger>
              <SelectContent>
                {choices.map((m) => (
                  <SelectItem key={m.id} value={m.id}>
                    <span dir="ltr">{m.fileName}</span>
                  </SelectItem>
                ))}
              </SelectContent>
            </Select>
          )}
        </div>
      )}
      {error && (
        <p className="flex items-center gap-1 text-xs font-medium text-destructive" id={`${id}-error`}>
          <WarningCircleIcon className="size-4 shrink-0" aria-hidden="true" />
          {error}
        </p>
      )}
    </div>
  )
}
