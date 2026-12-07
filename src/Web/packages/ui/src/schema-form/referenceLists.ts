/**
 * Reference lists in JSON Schemas: a field with `"x-dsp-list": "<list code>"` takes its choices from a list managed in the
 * back office (Reference module). Before rendering, each such subschema gets `oneOf: [{ const, title }]` with the list's
 * active items labelled in the current language; the server expands the same keyword to an `enum` when validating.
 * Pure functions (no imports) so they run in Node tests as well.
 */

export const LIST_KEYWORD = 'x-dsp-list'

export interface ReferenceListItem {
  code: string
  labels: Record<string, string>
  parentCode?: string | null
}

export interface ReferenceListData {
  code: string
  version?: number
  items: ReferenceListItem[]
}

type Node = Record<string, unknown>
const isNode = (v: unknown): v is Node => !!v && typeof v === 'object' && !Array.isArray(v)

/** The list codes a schema references (anywhere: properties, items, then/else, allOf…). */
export function listCodesIn(schema: unknown): string[] {
  const codes = new Set<string>()
  const visit = (v: unknown, depth: number) => {
    if (depth > 30) return
    if (Array.isArray(v)) return v.forEach((x) => visit(x, depth + 1))
    if (!isNode(v)) return
    if (typeof v[LIST_KEYWORD] === 'string') codes.add(v[LIST_KEYWORD] as string)
    for (const child of Object.values(v)) visit(child, depth + 1)
  }
  visit(schema, 0)
  return [...codes]
}

/** A label in `lang`, else English, else any. */
export function itemLabel(item: ReferenceListItem, lang: string): string {
  return item.labels[lang] ?? item.labels.en ?? Object.values(item.labels)[0] ?? item.code
}

/**
 * A copy of the schema with every `x-dsp-list` subschema given `oneOf` choices from the loaded lists. A list that is not
 * loaded (unknown or failed) is left as is, so the field stays usable and the server decides.
 */
export function resolveListRefs<T>(schema: T, lists: Record<string, ReferenceListData | undefined>, lang: string): T {
  const visit = (v: unknown, depth: number): unknown => {
    if (depth > 30) return v
    if (Array.isArray(v)) return v.map((x) => visit(x, depth + 1))
    if (!isNode(v)) return v
    const out: Node = {}
    for (const [key, child] of Object.entries(v)) out[key] = visit(child, depth + 1)
    const code = v[LIST_KEYWORD]
    const list = typeof code === 'string' ? lists[code] : undefined
    if (list) {
      delete out.enum
      out.oneOf = list.items.map((i) => ({ const: i.code, title: itemLabel(i, lang) }))
    }
    return out
  }
  return visit(schema, 0) as T
}
