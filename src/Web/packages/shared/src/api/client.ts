import i18n from 'i18next'
import type { ProblemDetails } from './types'

export class ApiError extends Error {
  readonly status: number
  readonly problem: ProblemDetails

  constructor(status: number, problem: ProblemDetails) {
    super(problem.detail || problem.title || `HTTP ${status}`)
    this.name = 'ApiError'
    this.status = status
    this.problem = problem
  }
}

type TokenProvider = () => Promise<string | null | undefined>

let tokenProvider: TokenProvider = async () => null
let apiBase = '/api'

/** Called once by each app: where to get the bearer token from (its OIDC UserManager). */
export function configureApi(options: { getAccessToken: TokenProvider; baseUrl?: string }) {
  tokenProvider = options.getAccessToken
  if (options.baseUrl !== undefined) apiBase = options.baseUrl
}

export interface RequestOptions {
  method?: string
  body?: unknown
  /** Array values repeat the parameter (?f.status=Open&f.status=Claimed). */
  query?: Record<string, string | number | readonly string[] | undefined | null>
  /** Attach the bearer token (default true). */
  auth?: boolean
  signal?: AbortSignal
}

async function toApiError(res: Response): Promise<ApiError> {
  let problem: ProblemDetails = { status: res.status, title: res.statusText }
  const type = res.headers.get('content-type') ?? ''
  if (type.includes('json')) {
    try {
      problem = { status: res.status, ...((await res.json()) as ProblemDetails) }
    } catch {
      // keep default
    }
  }
  return new ApiError(res.status, problem)
}

function buildUrl(path: string, query?: RequestOptions['query']): string {
  const qs = new URLSearchParams()
  for (const [k, v] of Object.entries(query ?? {})) {
    if (Array.isArray(v)) for (const item of v) qs.append(k, item)
    else if (v !== undefined && v !== null && v !== '') qs.set(k, String(v))
  }
  const s = qs.toString()
  return apiBase + path + (s ? `?${s}` : '')
}

/** fetch against the gateway: bearer token, JSON/multipart bodies, RFC 7807 errors as ApiError. */
export async function apiFetch(path: string, { method = 'GET', body, query, auth = true, signal }: RequestOptions = {}): Promise<Response> {
  // The reader's language: lists sort localized names in it.
  const headers: Record<string, string> = { Accept: 'application/json', ...(i18n.language ? { 'Accept-Language': i18n.language } : {}) }
  if (auth) {
    const token = await tokenProvider()
    if (token) headers.Authorization = `Bearer ${token}`
  }
  let payload: BodyInit | undefined
  if (body instanceof FormData) {
    payload = body
  } else if (body !== undefined) {
    headers['Content-Type'] = 'application/json'
    payload = JSON.stringify(body)
  }

  let res: Response
  try {
    res = await fetch(buildUrl(path, query), { method, headers, body: payload, signal })
  } catch (err) {
    if (err instanceof DOMException && err.name === 'AbortError') throw err
    throw new ApiError(0, { title: 'Network error', detail: (err as Error).message })
  }
  if (!res.ok) throw await toApiError(res)
  return res
}

export async function apiJson<T>(path: string, options?: RequestOptions): Promise<T> {
  const res = await apiFetch(path, options)
  if (res.status === 204 || res.headers.get('content-length') === '0') return undefined as T
  const text = await res.text()
  return (text ? JSON.parse(text) : undefined) as T
}

/** Validation errors as a flat map: path (e.g. "guardian/phone", "siblings/0/name") -> message. */
export function problemFieldErrors(error: unknown): Record<string, string> {
  if (!(error instanceof ApiError) || !error.problem.errors) return {}
  const out: Record<string, string> = {}
  for (const [key, messages] of Object.entries(error.problem.errors)) {
    if (messages?.length) out[key.replace(/^\//, '').replace(/\./g, '/')] = messages.join(' ')
  }
  return out
}

type ErrorSchemaNode = { __errors?: string[]; [key: string]: ErrorSchemaNode | string[] | undefined }

/**
 * Converts ProblemDetails validation errors (JSON-Pointer-like paths without the leading slash)
 * into an RJSF error schema, so server errors show on the matching form fields (RJSF `extraErrors`).
 * Errors whose path is empty or not part of the data land on the root.
 */
export function problemToErrorSchema(error: unknown): ErrorSchemaNode | undefined {
  const flat = problemFieldErrors(error)
  const keys = Object.keys(flat)
  if (!keys.length) return undefined
  const root: ErrorSchemaNode = {}
  for (const path of keys) {
    let node = root
    for (const part of path.split('/').filter(Boolean)) {
      node = (node[part] ??= {}) as ErrorSchemaNode
    }
    node.__errors = [...(node.__errors ?? []), flat[path]]
  }
  return root
}
