import { InfoIcon } from '@phosphor-icons/react'
import { useMemo, useState } from 'react'
import { toast } from 'sonner'
import { ProblemAlert } from '@/components/app/ProblemAlert'
import { Spinner } from '@/components/app/Spinner'
import { LField, RadioChoice, TextInput } from '@/components/fields'
import { useEmptyL } from '@/components/useEmptyL'
import { Alert, AlertDescription } from '@/components/ui/alert'
import { Button } from '@/components/ui/button'
import { Label } from '@/components/ui/label'
import { Sheet, SheetContent, SheetDescription, SheetFooter, SheetHeader, SheetTitle } from '@/components/ui/sheet'
import { Switch } from '@/components/ui/switch'
import { problemFieldErrors, useLocale, type L } from '@/shared'
import { contentApi, mediaSrc, normaliseErrorKeys, type HeroSlide, type HeroSlideInput, type Media, type SlideKind } from './contentApi'
import { MediaSlot } from './MediaSlot'

/** ISO timestamp ⇄ value of <input type="datetime-local"> (local time, minutes). */
const toLocalInput = (iso?: string | null) => {
  if (!iso) return ''
  const d = new Date(iso)
  if (Number.isNaN(d.getTime())) return ''
  const pad = (n: number) => String(n).padStart(2, '0')
  return `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}T${pad(d.getHours())}:${pad(d.getMinutes())}`
}
const fromLocalInput = (v: string) => (v ? new Date(v).toISOString() : null)

const filled = (l: L | null | undefined) => !!l && Object.values(l).some((x) => x?.trim())

interface Draft {
  kind: SlideKind
  videoMediaIds: string[]
  posterMediaId: string | null
  imageMediaId: string | null
  title: L
  subtitle: L
  alt: L
  ctaLabel: L
  ctaHref: string
  durationSeconds: number
  startsAt: string
  endsAt: string
  isActive: boolean
}

/** Create / edit a hero slide in a side sheet: kind, media (upload with progress), localised texts, CTA, duration and schedule. */
export function SlideEditor({ slide, library, onLibraryChange, onClose, onSaved }: { slide?: HeroSlide; library: Media[]; onLibraryChange: (m: Media) => void; onClose: () => void; onSaved: () => void }) {
  const { t, languages, requiredLanguages } = useLocale()
  const emptyL = useEmptyL()
  const [draft, setDraft] = useState<Draft>(() => ({
    kind: slide?.kind ?? 'video',
    videoMediaIds: slide?.videoMediaIds ?? [],
    posterMediaId: slide?.posterMediaId ?? null,
    imageMediaId: slide?.imageMediaId ?? null,
    title: { ...emptyL(), ...slide?.title },
    subtitle: { ...emptyL(), ...slide?.subtitle },
    alt: { ...emptyL(), ...slide?.alt },
    ctaLabel: { ...emptyL(), ...slide?.cta?.label },
    ctaHref: slide?.cta?.href ?? '',
    durationSeconds: slide?.durationSeconds ?? 7,
    startsAt: toLocalInput(slide?.startsAt),
    endsAt: toLocalInput(slide?.endsAt),
    isActive: slide?.isActive ?? true,
  }))
  const [submitted, setSubmitted] = useState(false)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<unknown>()
  const [serverErrors, setServerErrors] = useState<Record<string, string>>({})
  const set = (patch: Partial<Draft>) => setDraft((d) => ({ ...d, ...patch }))

  // client-side rules (same as the service: docs/api-contract.md §9)
  const clientErrors = useMemo(() => {
    const e: Record<string, string> = {}
    const req = t('validation.required')
    for (const code of requiredLanguages) {
      if (!draft.title[code]?.trim()) e[`title/${code}`] = req
      if (!draft.alt[code]?.trim()) e[`alt/${code}`] = req
      if (filled(draft.subtitle) && !draft.subtitle[code]?.trim()) e[`subtitle/${code}`] = t('content.completeAllLanguages')
      if (filled(draft.ctaLabel) && !draft.ctaLabel[code]?.trim()) e[`cta/label/${code}`] = t('content.completeAllLanguages')
    }
    if (draft.kind === 'video') {
      if (draft.videoMediaIds.length === 0) e.videoMediaIds = t('content.needVideo')
      if (!draft.posterMediaId) e.posterMediaId = t('content.needPoster')
    } else {
      if (!draft.imageMediaId) e.imageMediaId = t('content.needImage')
      if (!(draft.durationSeconds >= 3 && draft.durationSeconds <= 30)) e.durationSeconds = t('content.durationRange')
    }
    const hasCta = filled(draft.ctaLabel) || !!draft.ctaHref.trim()
    if (hasCta && !/^(\/(?!\/)|https:\/\/)\S*$/.test(draft.ctaHref.trim())) e['cta/href'] = t('content.hrefRule')
    if (hasCta && !filled(draft.ctaLabel)) e['cta/label/' + (requiredLanguages[0] ?? 'en')] = req
    if (draft.startsAt && draft.endsAt && new Date(draft.endsAt) <= new Date(draft.startsAt)) e.endsAt = t('content.endAfterStart')
    return e
  }, [draft, requiredLanguages, t])

  const errors = { ...(submitted ? clientErrors : {}), ...serverErrors }
  const langErrors = (prefix: string) => Object.fromEntries(languages.map((x) => [x.code, errors[`${prefix}/${x.code}`] ?? errors[prefix]]))

  const save = async () => {
    setSubmitted(true)
    setServerErrors({})
    setError(undefined)
    if (Object.keys(clientErrors).length > 0) {
      toast.error(t('content.fixErrors'))
      return
    }
    const hasCta = filled(draft.ctaLabel) || !!draft.ctaHref.trim()
    const body: HeroSlideInput = {
      kind: draft.kind,
      videoMediaIds: draft.kind === 'video' ? draft.videoMediaIds : [],
      posterMediaId: draft.kind === 'video' ? draft.posterMediaId : null,
      imageMediaId: draft.kind === 'image' ? draft.imageMediaId : null,
      title: draft.title,
      subtitle: filled(draft.subtitle) ? draft.subtitle : null,
      alt: draft.alt,
      cta: hasCta ? { label: draft.ctaLabel, href: draft.ctaHref.trim() } : null,
      durationSeconds: draft.kind === 'image' ? draft.durationSeconds : undefined,
      startsAt: fromLocalInput(draft.startsAt),
      endsAt: fromLocalInput(draft.endsAt),
      isActive: draft.isActive,
    }
    setBusy(true)
    try {
      if (slide) await contentApi.updateSlide(slide.id, body)
      else await contentApi.createSlide(body)
      toast.success(t('content.slideSaved'))
      onSaved()
    } catch (err) {
      const fields = normaliseErrorKeys(problemFieldErrors(err))
      setServerErrors(fields)
      setError(err)
      toast.error(t('content.fixErrors'))
    } finally {
      setBusy(false)
    }
  }

  const previewSources = draft.videoMediaIds.map((id) => ({ id, type: library.find((m) => m.id === id)?.contentType }))

  return (
    <Sheet open onOpenChange={(o) => !o && !busy && onClose()}>
      <SheetContent side="right" className="w-full gap-0 p-0 sm:max-w-2xl">
        <form
          className="flex h-full min-h-0 flex-col"
          noValidate
          onSubmit={(e) => {
            e.preventDefault()
            void save()
          }}
        >
          <SheetHeader className="border-b p-6">
            <SheetTitle>{slide ? t('content.editSlide') : t('content.newSlide')}</SheetTitle>
            <SheetDescription>{t('content.editorLead')}</SheetDescription>
          </SheetHeader>
          <div className="min-h-0 flex-1 overflow-y-auto">
            <div className="flex flex-col gap-6 p-6">
              <ProblemAlert error={error} className="my-0" hideFieldErrors={Object.keys(serverErrors).length > 0} />

              <RadioChoice
                id="slide-kind"
                label={t('content.kind')}
                value={draft.kind}
                onChange={(kind) => set({ kind })}
                options={[
                  { value: 'video' as const, label: t('content.kindVideo') },
                  { value: 'image' as const, label: t('content.kindImage') },
                ]}
              />

              {draft.kind === 'video' ? (
                <section className="flex flex-col gap-4 rounded-lg border p-4">
                  <Alert variant="info">
                    <InfoIcon aria-hidden="true" />
                    <AlertDescription>{t('content.videoAdvice')}</AlertDescription>
                  </Alert>
                  <MediaSlot id="slide-videos" label={t('content.videoSources')} hint={t('content.videoSourcesHint')} kind="video" multiple isRequired value={draft.videoMediaIds} onChange={(videoMediaIds) => set({ videoMediaIds })} library={library} onUploaded={onLibraryChange} error={errors.videoMediaIds} />
                  <MediaSlot id="slide-poster" label={t('content.poster')} hint={t('content.posterHint')} kind="image" isRequired value={draft.posterMediaId ? [draft.posterMediaId] : []} onChange={(ids) => set({ posterMediaId: ids[0] ?? null })} library={library} onUploaded={onLibraryChange} error={errors.posterMediaId} />
                  {previewSources.length > 0 && (
                    <figure className="flex flex-col gap-2">
                      <figcaption className="text-sm font-medium">{t('content.livePreview')}</figcaption>
                      <video key={previewSources.map((s) => s.id).join()} className="h-auto max-h-96 w-auto max-w-full self-start rounded-lg border bg-muted object-contain" muted loop autoPlay playsInline controls poster={draft.posterMediaId ? mediaSrc(draft.posterMediaId, library) : undefined}>
                        {previewSources.map((s) => (
                          <source key={s.id} src={mediaSrc(s.id, library)} type={s.type} />
                        ))}
                      </video>
                    </figure>
                  )}
                </section>
              ) : (
                <section className="flex flex-col gap-4 rounded-lg border p-4">
                  <MediaSlot id="slide-image" label={t('content.image')} kind="image" isRequired value={draft.imageMediaId ? [draft.imageMediaId] : []} onChange={(ids) => set({ imageMediaId: ids[0] ?? null })} library={library} onUploaded={onLibraryChange} error={errors.imageMediaId} />
                  {draft.imageMediaId && <img src={mediaSrc(draft.imageMediaId, library)} alt="" className="h-auto max-h-96 w-auto max-w-full self-start rounded-lg border object-contain" />}
                  <TextInput id="slide-duration" type="number" label={t('content.duration')} hint={t('content.durationHint')} isRequired value={String(draft.durationSeconds)} onChange={(v) => set({ durationSeconds: Number(v) || 0 })} error={errors.durationSeconds} className="max-w-48" />
                </section>
              )}

              <LField id="slide-title" label={t('content.title')} isRequired value={draft.title} onChange={(title) => set({ title })} errors={langErrors('title')} />
              <LField id="slide-subtitle" label={t('content.subtitle')} hint={t('content.subtitleHint')} multiline value={draft.subtitle} onChange={(subtitle) => set({ subtitle })} errors={langErrors('subtitle')} />
              <LField id="slide-alt" label={t('content.alt')} hint={t('content.altHint')} isRequired value={draft.alt} onChange={(alt) => set({ alt })} errors={langErrors('alt')} />

              <fieldset className="flex flex-col gap-3 rounded-lg border p-4">
                <legend className="px-1 text-sm font-semibold">{t('content.cta')}</legend>
                <p className="text-xs text-muted-foreground">{t('content.ctaHint')}</p>
                <LField id="slide-cta-label" label={t('content.ctaLabel')} value={draft.ctaLabel} onChange={(ctaLabel) => set({ ctaLabel })} errors={langErrors('cta/label')} />
                <TextInput id="slide-cta-href" label={t('content.ctaHref')} hint={t('content.hrefRule')} dir="ltr" placeholder="/services" value={draft.ctaHref} onChange={(ctaHref) => set({ ctaHref })} error={errors['cta/href']} />
              </fieldset>

              <fieldset className="flex flex-col gap-3 rounded-lg border p-4">
                <legend className="px-1 text-sm font-semibold">{t('content.schedule')}</legend>
                <p className="text-xs text-muted-foreground">{t('content.scheduleHint')}</p>
                <div className="grid gap-4 sm:grid-cols-2">
                  <TextInput id="slide-starts" label={t('content.startsAt')} value={draft.startsAt} onChange={(startsAt) => set({ startsAt })} error={errors.startsAt} type="datetime-local" />
                  <TextInput id="slide-ends" label={t('content.endsAt')} value={draft.endsAt} onChange={(endsAt) => set({ endsAt })} error={errors.endsAt} type="datetime-local" />
                </div>
                <div className="flex items-center justify-between gap-4 rounded-md bg-muted/50 p-3">
                  <div className="space-y-1">
                    <Label htmlFor="slide-active">{t('content.active')}</Label>
                    <p className="text-xs text-muted-foreground">{t('content.activeHint')}</p>
                  </div>
                  <Switch id="slide-active" checked={draft.isActive} onCheckedChange={(isActive) => set({ isActive })} />
                </div>
              </fieldset>
            </div>
          </div>
          <SheetFooter className="flex-row justify-end gap-2 border-t p-4">
            <Button type="button" variant="outline" disabled={busy} onClick={onClose}>
              {t('common.cancel')}
            </Button>
            <Button type="submit" disabled={busy}>
              {busy && <Spinner />}
              {t('common.save')}
            </Button>
          </SheetFooter>
        </form>
      </SheetContent>
    </Sheet>
  )
}
