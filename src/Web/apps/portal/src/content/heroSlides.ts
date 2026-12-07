import { fetchList, listQuery, type L } from '@dsp/shared'

/** Hero carousel slide managed in the back office (GET /api/content/hero-slides, public). */
export interface HeroSlide {
  id: string
  kind: 'video' | 'image'
  sources: Array<{ url: string; type: string }>
  posterUrl?: string | null
  imageUrl?: string | null
  title: L
  subtitle?: L | null
  alt: L
  cta?: { label: L; href: string } | null
  durationSeconds: number
}

let cache: Promise<HeroSlide[]> | undefined

/** Slides in display order; an empty list when the content service is unavailable (the hero shows static art). */
export function loadHeroSlides(): Promise<HeroSlide[]> {
  // A list endpoint like every other (one page of up to 20 slides is the carousel's whole content).
  cache ??= fetchList<HeroSlide>('/content/hero-slides', listQuery({ pageSize: 20 }))
    .then((r) => r.items.filter((s) => (s.kind === 'image' ? !!s.imageUrl : s.sources?.length > 0)))
    .catch(() => {
      cache = undefined
      return []
    })
  return cache
}
