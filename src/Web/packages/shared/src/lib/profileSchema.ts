/**
 * Reading an entity type's profile JSON Schema for display: field titles and readable values, including fields that only
 * exist in conditional branches (if/then/else, allOf, oneOf/anyOf) and choices written as `oneOf: [{ const, title }]`.
 * Pure functions (no imports) so they run in Node tests as well.
 */

type Schema = Record<string, unknown>

const asSchema = (value: unknown): Schema | undefined =>
  value && typeof value === 'object' && !Array.isArray(value) ? (value as Schema) : undefined

/** All properties a profile can have, including those defined in then/else/allOf/oneOf/anyOf branches (first definition wins). */
export function profileProperties(schema: unknown): Record<string, Schema> {
  const result: Record<string, Schema> = {}
  const visit = (node: Schema | undefined, depth: number) => {
    if (!node || depth > 8) return
    for (const [key, prop] of Object.entries(asSchema(node.properties) ?? {})) {
      const p = asSchema(prop)
      if (p && !(key in result)) result[key] = p
    }
    for (const branch of ['then', 'else']) visit(asSchema(node[branch]), depth + 1)
    for (const list of ['allOf', 'anyOf', 'oneOf']) {
      const items = node[list]
      if (Array.isArray(items)) for (const item of items) visit(asSchema(item), depth + 1)
    }
  }
  visit(asSchema(schema), 0)
  return result
}

/** A schema text: a string, or a { language: text } map. */
export function schemaText(value: unknown, lang: string): string | undefined {
  if (typeof value === 'string') return value
  const map = asSchema(value) as Record<string, string> | undefined
  return map ? (map[lang] ?? map.en ?? Object.values(map)[0]) : undefined
}

/** The title of a profile field, if the schema gives one. */
export function profileFieldTitle(schema: unknown, key: string, lang: string): string | undefined {
  return schemaText(profileProperties(schema)[key]?.title, lang)
}

/** Labels for choices: `oneOf/anyOf: [{ const, title }]`, or `enum` (titled by `enumNames` when present). */
function choiceTitle(prop: Schema, value: unknown, lang: string): string | undefined {
  for (const list of ['oneOf', 'anyOf']) {
    const options = prop[list]
    if (Array.isArray(options)) {
      const match = options.map(asSchema).find((o) => o && o.const === value)
      if (match) return schemaText(match.title, lang) ?? String(value)
    }
  }
  const items = asSchema(prop.items)
  if (items) return choiceTitle(items, value, lang)
  const values = prop.enum
  const names = prop.enumNames
  if (Array.isArray(values) && Array.isArray(names)) {
    const i = values.indexOf(value)
    if (i >= 0) return schemaText(names[i], lang)
  }
  return undefined
}

/** A readable value of a profile field: choice titles instead of codes, yes/no for booleans, lists joined. */
export function profileValueText(schema: unknown, key: string, value: unknown, lang: string, yesNo: { yes: string; no: string }): string {
  const prop = profileProperties(schema)[key] ?? {}
  if (typeof value === 'boolean') return value ? yesNo.yes : yesNo.no
  if (Array.isArray(value)) return value.map((v) => choiceTitle(prop, v, lang) ?? String(v)).join(', ')
  if (value === null || value === undefined) return ''
  if (typeof value === 'object') return JSON.stringify(value)
  return choiceTitle(prop, value, lang) ?? String(value)
}

/** "contactDetails" → "Contact details": a readable fallback when a form field has no title. */
export function humanizeKey(key: string): string {
  const words = key.replace(/[_-]+/g, ' ').replace(/([a-z0-9])([A-Z])/g, '$1 $2').trim().toLowerCase()
  return words ? words[0].toUpperCase() + words.slice(1) : key
}

/**
 * The top-level parts of an application form (its first-level properties, including those inside if/then/else), with their
 * titles: what an officer can return for correction, and what the citizen's correction page unlocks. `fallback` names an
 * untitled part (e.g. from UI text `formParts.<key>`) before the key itself is made readable.
 */
export function formParts(schema: unknown, lang: string, fallback?: (key: string) => string | undefined): Array<{ key: string; title: string }> {
  return Object.keys(profileProperties(schema)).map((key) => ({ key, title: profileFieldTitle(schema, key, lang) ?? fallback?.(key) ?? humanizeKey(key) }))
}
