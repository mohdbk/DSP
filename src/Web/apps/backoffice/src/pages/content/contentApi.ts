import { ApiError, apiJson, fetchAll, fetchList, type L, type ListQuery } from '@/shared'

/* Content service (docs/api-contract.md §9): portal hero carousel slides and their media. */

export type SlideKind = 'video' | 'image'
export type MediaKind = 'video' | 'image'

export interface Cta {
  label: L
  href: string
}

export interface HeroSlide {
  id: string
  sortOrder: number
  isActive: boolean
  isVisibleNow: boolean
  startsAt?: string | null
  endsAt?: string | null
  kind: SlideKind
  videoMediaIds: string[]
  posterMediaId?: string | null
  imageMediaId?: string | null
  sources: Array<{ url: string; type: string }>
  posterUrl?: string | null
  imageUrl?: string | null
  title: L
  subtitle?: L | null
  alt: L
  cta?: Cta | null
  durationSeconds: number
  updatedAt?: string
  updatedBy?: string
}

export interface HeroSlideInput {
  kind: SlideKind
  videoMediaIds?: string[]
  posterMediaId?: string | null
  imageMediaId?: string | null
  title: L
  subtitle?: L | null
  alt: L
  cta?: Cta | null
  durationSeconds?: number
  startsAt?: string | null
  endsAt?: string | null
  isActive: boolean
}

export interface Media {
  id: string
  kind: MediaKind
  fileName: string
  contentType: string
  size: number
  url: string
  uploadedAt: string
}

const enc = encodeURIComponent

export const contentApi = {
  slides: (signal?: AbortSignal) => fetchAll<HeroSlide>('/content/admin/hero-slides', signal, { sort: ['sortOrder'] }),
  createSlide: (body: HeroSlideInput) => apiJson<HeroSlide>('/content/admin/hero-slides', { method: 'POST', body }),
  updateSlide: (id: string, body: HeroSlideInput) => apiJson<HeroSlide>(`/content/admin/hero-slides/${enc(id)}`, { method: 'PUT', body }),
  deleteSlide: (id: string) => apiJson<void>(`/content/admin/hero-slides/${enc(id)}`, { method: 'DELETE' }),
  setActive: (id: string, active: boolean) => apiJson<void>(`/content/admin/hero-slides/${enc(id)}/${active ? 'activate' : 'deactivate'}`, { method: 'POST' }),
  reorder: (ids: string[]) => apiJson<void>('/content/admin/hero-slides/reorder', { method: 'POST', body: { ids } }),
  media: (kind?: MediaKind, signal?: AbortSignal) => fetchAll<Media>('/content/admin/media', signal, { sort: ['-uploadedAt'], filters: kind ? { kind: [kind] } : {} }),
  /** One page of the media library (search by file name, filter and facet by kind, sort by uploadedAt, fileName or size). */
  mediaList: (query: ListQuery, signal?: AbortSignal) => fetchList<Media>('/content/admin/media', query, signal),
  /** Renames a file (the extension stays). */
  renameMedia: (id: string, fileName: string) => apiJson<Media>(`/content/admin/media/${enc(id)}`, { method: 'PATCH', body: { fileName } }),
  deleteMedia: (id: string) => apiJson<void>(`/content/admin/media/${enc(id)}`, { method: 'DELETE' }),
}

/** Public URL of a media file (Range-capable stream). Prefer `mediaSrc`, whose address changes when the file is replaced. */
export const mediaUrl = (id: string) => `/api/content/media/${enc(id)}`

/** The file's versioned address from the library when known (so a replaced file is not served from cache). */
export const mediaSrc = (id: string, library: Media[]) => library.find((m) => m.id === id)?.url ?? mediaUrl(id)

export const VIDEO_TYPES = ['video/mp4', 'video/webm']
export const IMAGE_TYPES = ['image/jpeg', 'image/png', 'image/webp']
export const MAX_VIDEO_BYTES = 200 * 1024 * 1024
export const MAX_IMAGE_BYTES = 10 * 1024 * 1024

/**
 * POST /api/content/admin/media with upload progress (XMLHttpRequest — fetch has no upload progress).
 * Resolves with the stored media; rejects with ApiError (ProblemDetails) like the shared client.
 */
export function uploadMedia(file: File, token: string | undefined, onProgress: (percent: number) => void, signal?: AbortSignal, replaceId?: string): Promise<Media> {
  return new Promise((resolve, reject) => {
    const xhr = new XMLHttpRequest()
    // replaceId: POST …/media/{id}/replace keeps the id (slides using the file show the new one)
    xhr.open('POST', replaceId ? `/api/content/admin/media/${enc(replaceId)}/replace` : '/api/content/admin/media')
    xhr.setRequestHeader('Accept', 'application/json')
    if (token) xhr.setRequestHeader('Authorization', `Bearer ${token}`)
    xhr.upload.onprogress = (e) => e.lengthComputable && onProgress(Math.round((e.loaded / e.total) * 100))
    xhr.onload = () => {
      let body: unknown
      try {
        body = xhr.responseText ? JSON.parse(xhr.responseText) : undefined
      } catch {
        body = undefined
      }
      if (xhr.status >= 200 && xhr.status < 300) resolve(body as Media)
      else reject(new ApiError(xhr.status, { status: xhr.status, title: xhr.statusText, ...(body && typeof body === 'object' ? body : {}) }))
    }
    xhr.onerror = () => reject(new ApiError(0, { title: 'Network error' }))
    xhr.onabort = () => reject(new DOMException('Upload cancelled', 'AbortError'))
    signal?.addEventListener('abort', () => xhr.abort())
    const form = new FormData()
    form.append('file', file, file.name)
    xhr.send(form)
  })
}

export type SlideStatus = 'active' | 'scheduled' | 'expired' | 'inactive'

/** Active / Scheduled (starts later) / Expired (ended) / Inactive (switched off). */
export function slideStatus(s: Pick<HeroSlide, 'isActive' | 'startsAt' | 'endsAt'>, now: number): SlideStatus {
  if (!s.isActive) return 'inactive'
  if (s.endsAt && new Date(s.endsAt).getTime() <= now) return 'expired'
  if (s.startsAt && new Date(s.startsAt).getTime() > now) return 'scheduled'
  return 'active'
}

/** Server validation keys ("Title.ar", "title/ar", "cta/href") → normalised "title/ar". */
export function normaliseErrorKeys(errors: Record<string, string>): Record<string, string> {
  return Object.fromEntries(
    Object.entries(errors).map(([k, v]) => [
      k
        .replace(/^\$\.?/, '')
        .replace(/\[(\d+)\]/g, '/$1')
        .split(/[/.]/)
        .filter(Boolean)
        .map((p) => p.charAt(0).toLowerCase() + p.slice(1))
        .join('/'),
      v,
    ]),
  )
}
