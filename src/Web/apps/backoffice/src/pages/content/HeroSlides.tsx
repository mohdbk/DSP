import { ArrowDownIcon, ArrowUpIcon, CalendarBlankIcon, CheckCircleIcon, ClockCounterClockwiseIcon, MinusCircleIcon, type Icon, DotsSixVerticalIcon, FilmSlateIcon, ImageIcon, PencilSimpleIcon, PlusIcon, TrashIcon, VideoCameraIcon } from '@phosphor-icons/react'
import { useState } from 'react'
import { toast } from 'sonner'
import { P } from '@/access/permissions'
import { useAccess } from '@/access/useAccess'
import { ConfirmDialog } from '@/components/app/ConfirmDialog'
import { CardsSkeleton, EmptyState, Page, PageHeader } from '@/components/app/Page'
import { problemText } from '@/components/app/problem'
import { ProblemAlert } from '@/components/app/ProblemAlert'
import { ToneBadge } from '@/components/app/StatusBadges'
import { Button } from '@/components/ui/button'
import { Switch } from '@/components/ui/switch'
import { Tabs, TabsContent, TabsList, TabsTrigger } from '@/components/ui/tabs'
import { cn } from '@/lib/utils'
import { useAsync, useLocale } from '@/shared'
import { contentApi, slideStatus, type HeroSlide, type Media, type SlideStatus } from './contentApi'
import { MediaLibrary } from './MediaLibrary'
import { SlideEditor } from './SlideEditor'

const statusTone: Record<SlideStatus, 'green' | 'techblue' | 'slate' | 'camel'> = { active: 'green', scheduled: 'techblue', expired: 'camel', inactive: 'slate' }
const statusIcon: Record<SlideStatus, Icon> = { active: CheckCircleIcon, scheduled: CalendarBlankIcon, expired: ClockCounterClockwiseIcon, inactive: MinusCircleIcon }

/** Portal content → hero slides: order, activate, schedule and edit the portal home-page carousel. */
export default function HeroSlides() {
  const { t, l, formatDateTime, formatNumber } = useLocale()
  const { has } = useAccess()
  const canEdit = has(P.contentEdit)
  const slides = useAsync((signal) => contentApi.slides(signal), 'hero-slides')
  const media = useAsync((signal) => contentApi.media(undefined, signal), 'hero-media')
  // local edits (reorder, toggles, uploads) layered over the last loaded data
  const [orderOverride, setOrderOverride] = useState<{ base: HeroSlide[] | undefined; list: HeroSlide[] }>()
  const [uploaded, setUploaded] = useState<Media[]>([])
  const [editing, setEditing] = useState<{ slide?: HeroSlide }>()
  const [deleting, setDeleting] = useState<HeroSlide>()
  const [busy, setBusy] = useState<string>()
  const [dragId, setDragId] = useState<string>()
  const [now] = useState(() => Date.now())

  const order = orderOverride && orderOverride.base === slides.data ? orderOverride.list : [...(slides.data ?? [])].sort((a, b) => a.sortOrder - b.sortOrder)
  const setOrder = (next: HeroSlide[] | ((o: HeroSlide[]) => HeroSlide[])) => setOrderOverride({ base: slides.data, list: typeof next === 'function' ? next(order) : next })
  const library = [...uploaded.filter((u) => !(media.data ?? []).some((m) => m.id === u.id)), ...(media.data ?? [])]

  const saveOrder = async (next: HeroSlide[], announce: string) => {
    const previous = order
    setOrder(next)
    try {
      await contentApi.reorder(next.map((s) => s.id))
      toast.success(announce)
    } catch (err) {
      setOrder(previous)
      toast.error(problemText(err, t('common.errorTitle')))
    }
  }
  const move = (from: number, to: number) => {
    if (to < 0 || to >= order.length || from === to) return
    const next = [...order]
    const [x] = next.splice(from, 1)
    next.splice(to, 0, x)
    void saveOrder(next, t('content.movedTo', { title: l(x.title), n: formatNumber(to + 1) }))
  }

  const toggle = async (s: HeroSlide, active: boolean) => {
    setBusy(s.id)
    try {
      await contentApi.setActive(s.id, active)
      setOrder((o) => o.map((x) => (x.id === s.id ? { ...x, isActive: active } : x)))
      toast.success(t(active ? 'toast.activated' : 'toast.deactivated', { name: l(s.title) }))
    } catch (err) {
      toast.error(problemText(err, t('common.errorTitle')))
    } finally {
      setBusy(undefined)
    }
  }

  const remove = async () => {
    if (!deleting) return
    setBusy(deleting.id)
    try {
      await contentApi.deleteSlide(deleting.id)
      toast.success(t('toast.deleted', { name: l(deleting.title) }))
      slides.reload()
    } catch (err) {
      toast.error(problemText(err, t('common.errorTitle')))
    } finally {
      setBusy(undefined)
      setDeleting(undefined)
    }
  }

  return (
    <Page>
      <PageHeader
        title={t('nav.heroSlides')}
        description={t('content.lead')}
        actions={
          canEdit && (
            <Button onClick={() => setEditing({})}>
              <PlusIcon aria-hidden="true" />
              {t('content.newSlide')}
            </Button>
          )
        }
      />
      <Tabs defaultValue="slides">
        <TabsList>
          <TabsTrigger value="slides">
            <FilmSlateIcon aria-hidden="true" />
            {t('content.slides')}
          </TabsTrigger>
          <TabsTrigger value="media">
            <ImageIcon aria-hidden="true" />
            {t('content.mediaLibrary')}
          </TabsTrigger>
        </TabsList>
        <TabsContent value="slides" className="mt-4 flex flex-col gap-4">
          <ProblemAlert error={slides.error} actions={<Button size="sm" variant="outline" onClick={slides.reload}>{t('common.retry')}</Button>} />
          {slides.loading && !slides.data && <CardsSkeleton count={3} className="lg:grid-cols-1" />}
          {slides.data && order.length === 0 && <EmptyState icon={FilmSlateIcon} title={t('content.noSlides')} description={t('content.noSlidesHint')} />}
          {order.length > 0 && (
            <>
              {canEdit && <p className="text-sm text-muted-foreground">{t('content.reorderHint')}</p>}
              <ol className="flex flex-col gap-3" aria-label={t('content.slides')}>
                {order.map((s, i) => {
                  const status = slideStatus(s, now)
                  const thumb = s.kind === 'video' ? s.posterUrl : s.imageUrl
                  return (
                    <li
                      key={s.id}
                      draggable={canEdit}
                      onDragStart={(e) => {
                        setDragId(s.id)
                        e.dataTransfer.effectAllowed = 'move'
                      }}
                      onDragOver={(e) => {
                        if (dragId && dragId !== s.id) e.preventDefault()
                      }}
                      onDrop={(e) => {
                        e.preventDefault()
                        const from = order.findIndex((x) => x.id === dragId)
                        setDragId(undefined)
                        if (from >= 0) move(from, i)
                      }}
                      onDragEnd={() => setDragId(undefined)}
                      className={cn('flex flex-wrap items-center gap-4 rounded-xl border bg-card p-3 shadow-xs transition-colors motion-safe:duration-200', dragId === s.id && 'opacity-50', dragId && dragId !== s.id && 'border-dashed')}
                    >
                      {canEdit && <DotsSixVerticalIcon weight="bold" className="hidden size-5 shrink-0 cursor-grab text-muted-foreground sm:block" aria-hidden="true" />}
                      <span className="w-6 text-center text-sm font-semibold text-muted-foreground tabular-nums">{formatNumber(i + 1)}</span>
                      {/* The file's own shape (portrait, landscape or square), at a fixed height. */}
                      <div className="relative h-24 min-w-16 shrink-0 overflow-hidden rounded-lg border bg-muted">
                        {thumb ? <img src={thumb} alt={l(s.alt)} className="h-full w-auto max-w-44" loading="lazy" /> : null}
                        <span className="absolute start-1 bottom-1 flex items-center rounded bg-aeblack-950/70 p-0.5 text-whitely-50">
                          {s.kind === 'video' ? <VideoCameraIcon className="size-3.5" aria-label={t('content.kindVideo')} /> : <ImageIcon className="size-3.5" aria-label={t('content.kindImage')} />}
                        </span>
                      </div>
                      <div className="min-w-48 flex-1 space-y-1">
                        <p className="font-medium">{l(s.title)}</p>
                        {s.subtitle && l(s.subtitle) && <p className="line-clamp-2 text-sm text-muted-foreground">{l(s.subtitle)}</p>}
                        <div className="flex flex-wrap items-center gap-2 text-xs text-muted-foreground">
                          <ToneBadge tone={statusTone[status]} icon={statusIcon[status]} label={t(`content.status.${status}`)} />
                          {s.kind === 'image' && <span>{t('content.seconds', { n: formatNumber(s.durationSeconds) })}</span>}
                          {(s.startsAt || s.endsAt) && <span>{[s.startsAt && t('content.from', { at: formatDateTime(s.startsAt) }), s.endsAt && t('content.until', { at: formatDateTime(s.endsAt) })].filter(Boolean).join(' · ')}</span>}
                          {s.cta?.href && (
                            <span dir="ltr" className="font-mono">
                              {s.cta.href}
                            </span>
                          )}
                        </div>
                      </div>
                      {canEdit && (
                        <div className="flex items-center gap-1">
                          <Switch checked={s.isActive} disabled={busy === s.id} onCheckedChange={(v) => void toggle(s, v)} aria-label={t('content.activeFor', { title: l(s.title) })} className="me-2" />
                          <Button variant="ghost" size="icon-sm" disabled={i === 0} aria-label={t('content.moveUp', { title: l(s.title) })} onClick={() => move(i, i - 1)}>
                            <ArrowUpIcon aria-hidden="true" />
                          </Button>
                          <Button variant="ghost" size="icon-sm" disabled={i === order.length - 1} aria-label={t('content.moveDown', { title: l(s.title) })} onClick={() => move(i, i + 1)}>
                            <ArrowDownIcon aria-hidden="true" />
                          </Button>
                          <Button variant="ghost" size="icon-sm" aria-label={t('content.editFor', { title: l(s.title) })} onClick={() => setEditing({ slide: s })}>
                            <PencilSimpleIcon aria-hidden="true" />
                          </Button>
                          <Button variant="ghost" size="icon-sm" className="text-destructive hover:bg-destructive/10 hover:text-destructive" aria-label={t('content.deleteFor', { title: l(s.title) })} onClick={() => setDeleting(s)}>
                            <TrashIcon aria-hidden="true" />
                          </Button>
                        </div>
                      )}
                    </li>
                  )
                })}
              </ol>
            </>
          )}
        </TabsContent>
        <TabsContent value="media" className="mt-4">
          <MediaLibrary canEdit={canEdit} onChanged={media.reload} refreshKey={uploaded.length} />
        </TabsContent>
      </Tabs>

      {editing && (
        <SlideEditor
          key={editing.slide?.id ?? 'new'}
          slide={editing.slide}
          library={library}
          onLibraryChange={(m) => setUploaded((u) => [m, ...u])}
          onClose={() => setEditing(undefined)}
          onSaved={() => {
            setEditing(undefined)
            slides.reload()
            media.reload()
          }}
        />
      )}
      <ConfirmDialog
        open={!!deleting}
        onOpenChange={(o) => !o && setDeleting(undefined)}
        title={t('content.deleteSlide')}
        description={t('content.deleteSlideConfirm', { title: deleting ? l(deleting.title) : '' })}
        confirmLabel={t('content.deleteSlide')}
        destructive
        busy={!!deleting && busy === deleting.id}
        onConfirm={() => void remove()}
      />
    </Page>
  )
}
