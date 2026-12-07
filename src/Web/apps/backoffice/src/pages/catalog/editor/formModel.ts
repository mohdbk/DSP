/*
 * Form builder model ⇄ JSON Schema (draft-07) + RJSF UI schema. Pure functions (unit-tested): the builder edits a list
 * of sections and fields; the service document keeps the generated schema. Schemas the builder cannot represent
 * (arrays, conditions, deeper nesting…) return null from fromSchema, and the editor offers only the raw JSON.
 * Keywords the builder does not edit (minLength, x-dsp-searchable, ui:placeholder…) are kept per field.
 */

export type L = Record<string, string>

export type FieldType = 'text' | 'longText' | 'number' | 'date' | 'yesNo' | 'choice' | 'email' | 'phone' | 'emiratesId'

export const FIELD_TYPES: FieldType[] = ['text', 'longText', 'number', 'date', 'yesNo', 'choice', 'email', 'phone', 'emiratesId']

export interface ChoiceOption {
  value: string
  label: L
}

export interface BuilderField {
  key: string
  type: FieldType
  label: L
  help?: L
  required: boolean
  /** choice: a reference list (x-dsp-list) … */
  list?: string
  /** … or fixed options. */
  options?: ChoiceOption[]
  /** Schema / UI-schema keywords the builder keeps but does not edit. */
  schemaExtras?: Record<string, unknown>
  uiExtras?: Record<string, unknown>
}

export interface BuilderSection {
  /** '' = fields at the top level of the form (no group). */
  key: string
  title: L
  required: boolean
  fields: BuilderField[]
}

export interface BuilderModel {
  sections: BuilderSection[]
}

type Json = Record<string, unknown>

const isObj = (v: unknown): v is Json => !!v && typeof v === 'object' && !Array.isArray(v)

const asL = (v: unknown): L | undefined => {
  if (typeof v === 'string') return v ? { en: v } : undefined
  if (isObj(v)) {
    const out: L = {}
    for (const [k, x] of Object.entries(v)) if (typeof x === 'string') out[k] = x
    return Object.keys(out).length ? out : undefined
  }
  return undefined
}

const hasText = (l?: L) => !!l && Object.values(l).some((v) => v?.trim())

/** Keywords that define a field's type; anything else on a field is kept as an extra. */
const TYPE_KEYWORDS = new Set(['type', 'format', 'pattern', 'enum', 'x-dsp-list', 'title'])
const UI_KEYWORDS = new Set(['ui:title', 'ui:help', 'ui:widget', 'ui:enumNames'])
/** Structures the builder cannot represent. */
const UNSUPPORTED = ['items', 'oneOf', 'anyOf', 'allOf', 'if', 'then', 'else', '$ref', 'dependencies', 'patternProperties', 'additionalItems']

const EID_PATTERN = '^784-?[0-9]{4}-?[0-9]{7}-?[0-9]$'

function fieldFrom(key: string, s: Json, ui: Json, required: boolean): BuilderField | null {
  if (UNSUPPORTED.some((k) => k in s)) return null
  const widget = typeof ui['ui:widget'] === 'string' ? (ui['ui:widget'] as string) : undefined
  const pattern = typeof s.pattern === 'string' ? s.pattern : ''
  let type: FieldType
  if (s.type === 'boolean') type = 'yesNo'
  else if (s.type === 'number' || s.type === 'integer') type = 'number'
  else if (s.type === 'string') {
    if (s.format === 'date' || widget === 'date') type = 'date'
    else if (s.format === 'email') type = 'email'
    else if (s.format === 'tel' || widget === 'contactNumber') type = 'phone'
    else if (pattern.includes('784') || widget === 'emiratesId') type = 'emiratesId'
    else if (typeof s['x-dsp-list'] === 'string' || Array.isArray(s.enum)) type = 'choice'
    else if (widget === 'textarea') type = 'longText'
    else type = 'text'
  } else return null
  // A widget the builder doesn't map (e.g. "radio") is kept as an extra only for plain text fields.
  const field: BuilderField = { key, type, label: asL(ui['ui:title']) ?? asL(s.title) ?? { en: key }, required }
  const help = asL(ui['ui:help'])
  if (help) field.help = help
  if (type === 'choice') {
    if (typeof s['x-dsp-list'] === 'string') field.list = s['x-dsp-list'] as string
    else {
      const values = (s.enum as unknown[]).map(String)
      const names = ui['ui:enumNames']
      field.options = values.map((value, i) => {
        const label: L = {}
        if (Array.isArray(names)) label.en = String(names[i] ?? value)
        else if (isObj(names)) for (const [lang, list] of Object.entries(names)) if (Array.isArray(list)) label[lang] = String(list[i] ?? value)
        return { value, label: Object.keys(label).length ? label : { en: value } }
      })
    }
  }
  const schemaExtras = Object.fromEntries(Object.entries(s).filter(([k]) => !TYPE_KEYWORDS.has(k)))
  if (type === 'number' && s.type === 'integer') schemaExtras.type = 'integer'
  if (type === 'emiratesId' && pattern && pattern !== EID_PATTERN) schemaExtras.pattern = pattern
  const keepWidget = widget && !['date', 'contactNumber', 'emiratesId', 'textarea'].includes(widget)
  const uiExtras = Object.fromEntries(Object.entries(ui).filter(([k]) => !UI_KEYWORDS.has(k) || (k === 'ui:widget' && keepWidget)))
  if (Object.keys(schemaExtras).length) field.schemaExtras = schemaExtras
  if (Object.keys(uiExtras).length) field.uiExtras = uiExtras
  return field
}

/** The builder model of a schema, or null when the schema uses something the builder cannot show. */
export function fromSchema(schema: unknown, uiSchema: unknown): BuilderModel | null {
  if (!isObj(schema) || schema.type !== 'object') return null
  if (UNSUPPORTED.some((k) => k in schema)) return null
  const props = isObj(schema.properties) ? schema.properties : {}
  const ui = isObj(uiSchema) ? uiSchema : {}
  const required = new Set(Array.isArray(schema.required) ? schema.required.map(String) : [])
  // Top-level fields keep their place between groups: each run of them is an unnamed section.
  const sections: BuilderSection[] = []
  for (const [key, raw] of Object.entries(props)) {
    if (!isObj(raw)) return null
    const childUi = isObj(ui[key]) ? (ui[key] as Json) : {}
    if (raw.type === 'object') {
      if (UNSUPPORTED.some((k) => k in raw)) return null
      const sectionRequired = new Set(Array.isArray(raw.required) ? raw.required.map(String) : [])
      const section: BuilderSection = { key, title: asL(childUi['ui:title']) ?? asL(raw.title) ?? { en: key }, required: required.has(key), fields: [] }
      for (const [fk, fraw] of Object.entries(isObj(raw.properties) ? raw.properties : {})) {
        if (!isObj(fraw) || fraw.type === 'object') return null // only one level of grouping
        const field = fieldFrom(fk, fraw, isObj(childUi[fk]) ? (childUi[fk] as Json) : {}, sectionRequired.has(fk))
        if (!field) return null
        section.fields.push(field)
      }
      sections.push(section)
    } else {
      const field = fieldFrom(key, raw, childUi, required.has(key))
      if (!field) return null
      const last = sections.at(-1)
      if (last && !last.key) last.fields.push(field)
      else sections.push({ key: '', title: {}, required: false, fields: [field] })
    }
  }
  return { sections: sections.length ? sections : [{ key: '', title: {}, required: false, fields: [] }] }
}

function fieldSchema(f: BuilderField): { schema: Json; ui: Json } {
  const schema: Json = {}
  const ui: Json = { 'ui:title': f.label }
  switch (f.type) {
    case 'yesNo':
      schema.type = 'boolean'
      break
    case 'number':
      schema.type = 'number'
      break
    case 'date':
      Object.assign(schema, { type: 'string', format: 'date' })
      ui['ui:widget'] = 'date'
      break
    case 'email':
      Object.assign(schema, { type: 'string', format: 'email' })
      break
    case 'phone':
      // The portal's form picks the AEGOV contact-number widget from format "tel".
      Object.assign(schema, { type: 'string', format: 'tel' })
      break
    case 'emiratesId':
      // … and the AEGOV Emirates ID widget from the 784 pattern.
      Object.assign(schema, { type: 'string', pattern: EID_PATTERN })
      break
    case 'choice':
      schema.type = 'string'
      if (f.list) schema['x-dsp-list'] = f.list
      else {
        const options = f.options ?? []
        schema.enum = options.map((o) => o.value)
        const langs = [...new Set(options.flatMap((o) => Object.keys(o.label)))]
        ui['ui:enumNames'] = Object.fromEntries(langs.map((lang) => [lang, options.map((o) => o.label[lang] || o.value)]))
      }
      break
    case 'longText':
      schema.type = 'string'
      ui['ui:widget'] = 'textarea'
      break
    default:
      schema.type = 'string'
  }
  Object.assign(schema, f.schemaExtras)
  if (hasText(f.help)) ui['ui:help'] = f.help
  Object.assign(ui, f.uiExtras)
  return { schema, ui }
}

/** JSON Schema + UI schema of a builder model (property order = builder order). */
export function toSchema(model: BuilderModel): { schema: Json; uiSchema: Json } {
  const properties: Json = {}
  const required: string[] = []
  const uiSchema: Json = {}
  for (const section of model.sections) {
    if (!section.key) {
      for (const f of section.fields) {
        const { schema, ui } = fieldSchema(f)
        properties[f.key] = schema
        uiSchema[f.key] = ui
        if (f.required) required.push(f.key)
      }
      continue
    }
    const sectionProps: Json = {}
    const sectionRequired: string[] = []
    const sectionUi: Json = { 'ui:title': section.title }
    for (const f of section.fields) {
      const { schema, ui } = fieldSchema(f)
      sectionProps[f.key] = schema
      sectionUi[f.key] = ui
      if (f.required) sectionRequired.push(f.key)
    }
    properties[section.key] = { type: 'object', ...(sectionRequired.length ? { required: sectionRequired } : {}), properties: sectionProps }
    uiSchema[section.key] = sectionUi
    if (section.required) required.push(section.key)
  }
  return {
    schema: { $schema: 'http://json-schema.org/draft-07/schema#', type: 'object', ...(required.length ? { required } : {}), properties },
    uiSchema,
  }
}

/** A field key from an English label: "Date of birth" → "dateOfBirth" (unique within its section). */
export function keyFrom(label: string, taken: readonly string[]): string {
  const words = label
    .normalize('NFKD')
    .replace(/[^\w\s]/g, ' ')
    .trim()
    .split(/\s+/)
    .filter(Boolean)
  let key = words.map((w, i) => (i === 0 ? w.toLowerCase() : w.charAt(0).toUpperCase() + w.slice(1).toLowerCase())).join('') || 'field'
  if (/^\d/.test(key)) key = `f${key}`
  let candidate = key
  for (let n = 2; taken.includes(candidate); n++) candidate = `${key}${n}`
  return candidate
}
