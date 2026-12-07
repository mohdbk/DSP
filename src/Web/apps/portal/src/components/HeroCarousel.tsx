import { AegovButton, AegovLink } from '@aegov/designsystem-react'
import { useAsync, useLocale, localePath } from '@dsp/shared'
import { ArrowEndIcon, CaretEndIcon, CaretStartIcon, PauseIcon, PlayIcon, cn, useReducedMotion } from '@dsp/ui'
import { useCallback, useEffect, useRef, useState } from 'react'
import { useTopics } from '../catalog/hooks'
import { loadHeroSlides, type HeroSlide } from '../content/heroSlides'
import { TopicIcon } from './TopicIcon'

/**
 * Static art when there are no slides (API down or nothing published): the catalogue's own topic icons as tiles
 * over a gold tint with hairline rings (the first four topics from the catalogue API, so back-office icon changes
 * show here; a fixed set only when topics can't load). Decorative only.
 */
function FallbackArt() {
  const topics = useTopics()
  const icons = (topics.data ?? []).slice(0, 4).map((tp) => tp.icon)
  // Fallback: the ministry's core areas (economy and business, tourism, investment, intellectual property).
  const tiles = icons.length ? icons : ['business', 'tourism', 'investment', 'trademark']
  // Stagger by column (tiles 0 and 2 are the first column) so tiles never overlap.
  const offsets = ['lg:translate-y-6', 'lg:-translate-y-2', 'lg:translate-y-6', 'lg:-translate-y-2']
  return (
    <div aria-hidden="true" className="relative grid size-full min-h-64 place-items-center overflow-hidden rounded-xl border border-aeblack-100 bg-primary-50">
      <span className="absolute -end-20 -bottom-20 size-96 rounded-full border border-primary-100" />
      <span className="absolute -end-8 -bottom-8 size-72 rounded-full border border-primary-100" />
      <span className="absolute -start-16 -top-16 size-64 rounded-full border border-primary-100" />
      <div className="relative grid grid-cols-2 gap-4 p-8 sm:gap-5">
        {tiles.map((icon, i) => (
          <span key={`${icon}-${i}`} className={cn('grid size-24 place-items-center rounded-2xl border border-primary-100 bg-whitely-50 text-primary-700 sm:size-28', offsets[i])}>
            <TopicIcon icon={icon} weight="duotone" className="size-11 sm:size-12" />
          </span>
        ))}
      </div>
    </div>
  )
}

/** One slide's media: video (active + next only) or image; poster under reduced motion. */
function SlideMedia({ slide, active, load, playing, reduced, alt, onEnded }: { slide: HeroSlide; active: boolean; load: boolean; playing: boolean; reduced: boolean; alt: string; onEnded: () => void }) {
  const ref = useRef<HTMLVideoElement>(null)
  const still = slide.kind === 'image' ? slide.imageUrl : slide.posterUrl

  useEffect(() => {
    const video = ref.current
    if (!video) return
    video.muted = true
    if (active && playing) {
      void video.play().catch(() => {
        // autoplay refused: the poster stays visible and the user can press play
      })
    } else {
      video.pause()
      if (!active) video.currentTime = 0
    }
  }, [active, playing])

  if (slide.kind === 'video' && !reduced && load) {
    return (
      <video
        ref={ref}
        className="size-full object-cover"
        muted
        playsInline
        autoPlay={active && playing}
        preload="metadata"
        poster={slide.posterUrl ?? undefined}
        aria-label={alt}
        onEnded={onEnded}
      >
        {slide.sources.map((s) => (
          <source key={s.url} src={s.url} type={s.type} />
        ))}
      </video>
    )
  }
  return still ? <img src={still} alt={alt} loading={active ? 'eager' : 'lazy'} decoding="async" className="size-full object-cover" /> : <div className="size-full bg-aeblack-900" role="img" aria-label={alt} />
}

/**
 * Hero media card (docs/frontend-standards.md §4 "Hero carousel exception"): back-office managed slides, muted
 * portrait video/images, crossfade, advance on video end / after `durationSeconds`, visible pause/play, previous/next
 * and indicators, pause on hover/focus and when the tab is hidden, posters without autoplay under reduced motion.
 */
/** Slide text may say "{serviceCount}": it is replaced by the live published count, so no slide states a stale number. */
export function HeroCarousel({ className, serviceCount }: { className?: string; serviceCount?: number }) {
  const fill = (text: string) => text.replace(/\{serviceCount\}/g, serviceCount === undefined ? '' : String(serviceCount))
  const { t, l } = useLocale()
  const { data, loading } = useAsync(() => loadHeroSlides(), 'hero-slides')
  const slides = data ?? []
  const reduced = useReducedMotion()
  const [index, setIndex] = useState(0)
  const [userPaused, setUserPaused] = useState(false)
  const [hovered, setHovered] = useState(false)
  const [focused, setFocused] = useState(false)
  const [hidden, setHidden] = useState(() => typeof document !== 'undefined' && document.hidden)

  useEffect(() => {
    const onVisibility = () => setHidden(document.hidden)
    document.addEventListener('visibilitychange', onVisibility)
    return () => document.removeEventListener('visibilitychange', onVisibility)
  }, [])

  const count = slides.length
  const current = count ? index % count : 0
  const playing = count > 0 && !reduced && !userPaused && !hovered && !focused && !hidden
  const go = useCallback((i: number) => setIndex(((i % count) + count) % count), [count])
  const next = useCallback(() => go(current + 1), [go, current])

  // Images (and videos as a safety net when "ended" never fires) advance after their duration.
  const slide = slides[current]
  useEffect(() => {
    if (!playing || !slide || count < 2) return
    const seconds = slide.kind === 'image' ? slide.durationSeconds || 6 : (slide.durationSeconds || 8) + 4
    const timer = window.setTimeout(next, seconds * 1000)
    return () => window.clearTimeout(timer)
  }, [playing, slide, count, next])

  // Until the slides are known, a quiet surface of the same size (no flash of the fallback art before a video).
  if (!count && loading && !data) return <div className={className}><div aria-hidden="true" className="skeleton size-full min-h-64 rounded-xl" /></div>
  if (!count) return <div className={className}><FallbackArt /></div>

  const showControls = count > 1 || slide?.kind === 'video'
  return (
    <section
      aria-roledescription="carousel"
      aria-label={t('hero.carouselLabel')}
      className={cn('group/hero relative overflow-hidden rounded-xl bg-aeblack-950', className)}
      onMouseEnter={() => setHovered(true)}
      onMouseLeave={() => setHovered(false)}
      onFocus={() => setFocused(true)}
      onBlur={(e) => {
        if (!e.currentTarget.contains(e.relatedTarget as Node | null)) setFocused(false)
      }}
    >
      <div aria-live={playing ? 'off' : 'polite'} className="absolute inset-0">
        {slides.map((s, i) => {
          const active = i === current
          const alt = l(s.alt)
          return (
            <div
              key={s.id}
              role="group"
              aria-roledescription="slide"
              aria-label={t('hero.slideLabel', { index: i + 1, count, title: fill(l(s.title)) })}
              aria-hidden={!active}
              className={cn('absolute inset-0 transition-opacity duration-700 ease-out', active ? 'opacity-100' : 'pointer-events-none opacity-0')}
            >
              <SlideMedia slide={s} active={active} load={active || i === (current + 1) % count} playing={playing} reduced={reduced} alt={alt} onEnded={next} />
              {/* Scrim keeps the caption at AA contrast over any frame. */}
              <div aria-hidden="true" className="absolute inset-x-0 bottom-0 h-3/4 bg-linear-to-t from-aeblack-950 via-aeblack-950/60 to-transparent" />
              <div className="absolute inset-x-0 bottom-0 flex flex-col gap-2 p-5 pb-20 text-whitely-50 sm:p-6 sm:pb-20">
                <p className="text-xl font-semibold text-balance">{fill(l(s.title))}</p>
                {s.subtitle && <p className="hidden text-sm text-whitely-200 sm:block">{fill(l(s.subtitle))}</p>}
                {s.cta && active && (
                  <div className="mt-1">
                    <AegovLink href={localePath(s.cta.href)} appearance="solid" variant="secondary" size="sm">
                      {l(s.cta.label)}
                      <ArrowEndIcon className="size-4" />
                    </AegovLink>
                  </div>
                )}
              </div>
            </div>
          )
        })}
      </div>

      {showControls && (
        <div className="absolute inset-x-0 bottom-0 flex items-center justify-between gap-2 p-4 sm:px-6">
          <div className="flex items-center gap-1.5">
            {count > 1 &&
              slides.map((s, i) => (
                <AegovButton
                  key={s.id}
                  appearance="link"
                  variant="neutral-min"
                  size="sm"
                  isIcon
                  aria-label={t('hero.goToSlide', { index: i + 1, title: fill(l(s.title)) })}
                  aria-current={i === current ? 'true' : undefined}
                  onAegovButtonClick={() => go(i)}
                >
                  <span aria-hidden="true" className={cn('block h-1 rounded-full transition-dot duration-300 ease-out', i === current ? 'w-7 bg-whitely-50' : 'w-3 bg-whitely-50/60')} />
                </AegovButton>
              ))}
          </div>
          <div className="flex items-center gap-1.5">
            {count > 1 && (
              <AegovButton className="on-media" appearance="solid" variant="neutral-min" size="sm" isIcon aria-label={t('hero.previous')} onAegovButtonClick={() => go(current - 1)}>
                <CaretStartIcon className="size-4" />
              </AegovButton>
            )}
            {!reduced && (
              <AegovButton className="on-media" appearance="solid" variant="neutral-min" size="sm" isIcon aria-label={userPaused ? t('hero.play') : t('hero.pause')} onAegovButtonClick={() => setUserPaused((p) => !p)}>
                {userPaused ? <PlayIcon className="size-4" weight="fill" /> : <PauseIcon className="size-4" weight="fill" />}
              </AegovButton>
            )}
            {count > 1 && (
              <AegovButton className="on-media" appearance="solid" variant="neutral-min" size="sm" isIcon aria-label={t('hero.next')} onAegovButtonClick={() => go(current + 1)}>
                <CaretEndIcon className="size-4" />
              </AegovButton>
            )}
          </div>
        </div>
      )}
    </section>
  )
}
