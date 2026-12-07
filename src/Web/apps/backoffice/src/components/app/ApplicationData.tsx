import { useLocale, type L } from '@/shared'
import { useResolvedSchema } from '@dsp/ui'
import type { ReactNode } from 'react'

/* Staff-facing read-only view of application data, driven by the JSON Schema + UI schema snapshot the
   application was submitted under (labels, enum names and order from the UI schema, in the current
   language). Rendered with plain shadcn-styled markup — no form controls. */

type Schema = {
  type?: string | string[]
  title?: string
  format?: string
  enum?: unknown[]
  oneOf?: Array<{ const?: unknown; title?: string }>
  anyOf?: Array<{ const?: unknown; title?: string }>
  properties?: Record<string, Schema>
  items?: Schema
  $ref?: string
  definitions?: Record<string, Schema>
}
type Ui = Record<string, unknown>

const isObject = (v: unknown): v is Record<string, unknown> => !!v && typeof v === 'object' && !Array.isArray(v)

function useText() {
  const { l, lang, defaultLanguage } = useLocale()
  /** UI-schema strings may be plain text or a map of language -> text. */
  const text = (v: unknown): string | undefined => (typeof v === 'string' ? v : isObject(v) ? l(v as L) : undefined)
  /** ui:enumNames: string[] or { lang: string[] }. */
  const enumNames = (v: unknown): string[] | undefined => {
    if (Array.isArray(v)) return v.map((x) => text(x) ?? String(x))
    if (isObject(v)) {
      const list = (v[lang] ?? v[defaultLanguage] ?? Object.values(v)[0]) as unknown
      return Array.isArray(list) ? list.map(String) : undefined
    }
    return undefined
  }
  return { text, enumNames }
}

function resolve(schema: Schema, root: Schema): Schema {
  if (schema.$ref?.startsWith('#/definitions/')) return root.definitions?.[schema.$ref.slice(14)] ?? schema
  return schema
}

function Value({ schema, ui, value, root }: { schema: Schema; ui: Ui; value: unknown; root: Schema }) {
  const { t, formatDate, formatDateTime, formatNumber } = useLocale()
  const { enumNames } = useText()
  if (value === undefined || value === null || value === '') return <span className="text-muted-foreground">{t('common.noValue')}</span>
  const s = resolve(schema, root)
  if (Array.isArray(value)) {
    if (value.length === 0) return <span className="text-muted-foreground">{t('common.noValue')}</span>
    const items = resolve(s.items ?? {}, root)
    if (items.properties || value.some(isObject)) {
      return (
        <ol className="flex flex-col gap-3">
          {value.map((v, i) => (
            <li key={i} className="rounded-md border bg-muted/40 p-3">
              <p className="mb-2 text-xs font-semibold text-muted-foreground">#{formatNumber(i + 1)}</p>
              <Fields schema={items} ui={(ui.items as Ui) ?? {}} data={isObject(v) ? v : {}} root={root} />
            </li>
          ))}
        </ol>
      )
    }
    return <span>{value.map((v) => display(v)).join('، ')}</span>
  }
  if (isObject(value)) return <Fields schema={s} ui={ui} data={value} root={root} />
  return <span dir="auto">{display(value)}</span>

  function display(v: unknown): string {
    if (typeof v === 'boolean') return v ? t('common.yes') : t('common.no')
    // Choices of the field itself, or of its items (multi-select arrays).
    const options = s.oneOf ?? s.anyOf ?? s.items?.oneOf ?? s.items?.anyOf
    const optionIndex = options?.findIndex((o) => o.const === v) ?? -1
    if (options && optionIndex >= 0) return enumNames(ui['ui:enumNames'])?.[optionIndex] ?? options[optionIndex].title ?? String(v)
    if (s.enum) {
      const names = enumNames(ui['ui:enumNames'])
      const i = s.enum.indexOf(v)
      if (names && i >= 0 && names[i]) return names[i]
    }
    if (typeof v === 'number') return formatNumber(v)
    if (typeof v === 'string' && s.format === 'date') return formatDate(v)
    if (typeof v === 'string' && s.format === 'date-time') return formatDateTime(v)
    if (typeof v === 'string' && v.startsWith('data:')) return v.slice(5, v.indexOf(';')) || v.slice(0, 32)
    return String(v)
  }
}

function Fields({ schema, ui, data, root }: { schema: Schema; ui: Ui; data: Record<string, unknown>; root: Schema }) {
  const { text } = useText()
  const s = resolve(schema, root)
  const props = s.properties ?? {}
  const order = Array.isArray(ui['ui:order']) ? (ui['ui:order'] as string[]) : []
  const keys = [...new Set([...order.filter((k) => k !== '*' && k in props), ...Object.keys(props), ...Object.keys(data).filter((k) => !(k in props))])]
  const rows: ReactNode[] = []
  for (const key of keys) {
    const fieldUi = (ui[key] as Ui) ?? {}
    if (fieldUi['ui:widget'] === 'hidden') continue
    const fs = resolve(props[key] ?? {}, root)
    const label = text(fieldUi['ui:title']) ?? fs.title ?? key
    const nested = fs.properties && isObject(data[key])
    rows.push(
      nested ? (
        <div key={key} className="col-span-full space-y-3">
          <p className="border-b pb-1 text-sm font-semibold">{label}</p>
          <Fields schema={fs} ui={fieldUi} data={data[key] as Record<string, unknown>} root={root} />
        </div>
      ) : (
        <div key={key} className={Array.isArray(data[key]) && fs.items?.properties ? 'col-span-full min-w-0 space-y-1' : 'min-w-0 space-y-1'}>
          <dt className="text-xs font-medium text-muted-foreground">{label}</dt>
          <dd className="text-sm break-words">
            <Value schema={fs} ui={fieldUi} value={data[key]} root={root} />
          </dd>
        </div>
      ),
    )
  }
  return <dl className="grid gap-x-6 gap-y-4 sm:grid-cols-2">{rows}</dl>
}

/** Application data rendered read-only with the schema snapshot it was submitted under. */
export function ApplicationDataView({ form, data }: { form: { schema: object; uiSchema?: object }; data: Record<string, unknown> }) {
  const { lang } = useLocale()
  // Reference-list fields ("x-dsp-list") show the list's labels instead of codes.
  const schema = useResolvedSchema(form.schema, lang).schema as Schema
  return <Fields schema={schema} ui={(form.uiSchema ?? {}) as Ui} data={data ?? {}} root={schema} />
}
