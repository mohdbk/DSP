import { withTheme, type FormProps, type IChangeEvent } from '@rjsf/core'
import type { RJSFSchema, UiSchema } from '@rjsf/utils'
import validator from '@rjsf/validator-ajv8'
import { useEffect, useMemo, useRef, useState } from 'react'
import { aegovRjsfTheme } from './theme'
import { localizeErrors, translateUiSchema, type FormLanguage } from './translate'
import { useResolvedSchema } from './useReferenceLists'
import { Skeleton } from '../Skeleton'

const ThemedForm = withTheme(aegovRjsfTheme)

const PHONE_KEY = /(phone|mobile|tel)(number)?$/i
const EID_KEY = /(emirates_?id|eid|emiratesIdNumber)$/i

/**
 * UAE patterns everywhere without asking form authors to remember them: string fields that are clearly a phone
 * number (format "tel", a +971 pattern or a phone-like name) use the AEGOV contact-number widget, and Emirates ID
 * fields (a 784- pattern or an Emirates ID name) use the AEGOV Emirates ID widget. An explicit ui:widget always wins.
 */
function withUaePatterns(schema: RJSFSchema, ui: UiSchema | undefined): UiSchema {
  const walk = (node: RJSFSchema | undefined, u: Record<string, unknown>): Record<string, unknown> => {
    const props = (node?.properties ?? {}) as Record<string, RJSFSchema>
    const out: Record<string, unknown> = { ...u }
    for (const [key, child] of Object.entries(props)) {
      if (!child || typeof child !== 'object') continue
      const cu = { ...((u[key] as Record<string, unknown> | undefined) ?? {}) }
      if (child.type === 'object') {
        out[key] = walk(child, cu)
        continue
      }
      if (child.type === 'array' && child.items && typeof child.items === 'object' && (child.items as RJSFSchema).type === 'object') {
        out[key] = { ...cu, items: walk(child.items as RJSFSchema, (cu.items as Record<string, unknown> | undefined) ?? {}) }
        continue
      }
      if (child.type === 'string' && !cu['ui:widget'] && !child.enum && !child.oneOf) {
        const pattern = typeof child.pattern === 'string' ? child.pattern : ''
        if (child.format === 'tel' || pattern.includes('+971') ||PHONE_KEY.test(key)) cu['ui:widget'] = 'contactNumber'
        else if (pattern.includes('784') || EID_KEY.test(key)) cu['ui:widget'] = 'emiratesId'
      }
      if (Object.keys(cu).length) out[key] = cu
    }
    return out
  }
  return walk(schema, (ui ?? {}) as Record<string, unknown>) as UiSchema
}

export type { RJSFSchema, UiSchema, IChangeEvent }

export interface SchemaFormProps<T = Record<string, unknown>>
  extends Omit<FormProps<T>, 'validator' | 'schema' | 'uiSchema' | 'transformErrors' | 'onSubmit' | 'formContext'> {
  /** JSON Schema (draft-07, the ajv8 default). */
  schema: RJSFSchema
  /** UI schema; `ui:title`, `ui:description`, `ui:placeholder`, `ui:help`, `ui:enumNames` may be `{ en, ar }`. */
  uiSchema?: UiSchema<T>
  /** Defaults to <html lang>. */
  language?: FormLanguage
  /** Language used when a UI-schema map lacks the current one (the platform default). */
  fallbackLanguage?: FormLanguage
  /** Called with valid form data and the files picked in file widgets (keyed by field id). */
  onSubmit?: (data: T, files: Record<string, File>, event: IChangeEvent<T>) => void
}

/**
 * JSON Schema form renderer: @rjsf/core + ajv8 with the AEGOV component theme,
 * bilingual UI-schema labels, localised validation messages and reference-list choices ("x-dsp-list").
 */
export function SchemaForm<T = Record<string, unknown>>({ schema, uiSchema, language, fallbackLanguage, onSubmit, ...props }: SchemaFormProps<T>) {
  const lang: FormLanguage = language ?? (document.documentElement.lang || 'en')
  const translatedUi = useMemo(() => translateUiSchema(uiSchema, lang, fallbackLanguage), [uiSchema, lang, fallbackLanguage])
  const [formContext] = useState<{ files: Record<string, File> }>(() => ({ files: {} }))
  // Fields with "x-dsp-list" take their choices from back-office reference lists, labelled in the current language.
  const resolved = useResolvedSchema(schema, lang)
  // Errors show for a field once it was left, and for every field once the form was submitted, not for fields the
  // reader has not reached yet (validation on blur checks the whole form).
  const visited = useRef(new Set<string>())
  const submitted = useRef(false)
  const shown = (property: string | undefined) => {
    if (submitted.current || !property) return true
    const id = `root${property.replace(/\./g, '_')}`
    for (const v of visited.current) if (v === id || v.startsWith(`${id}_`)) return true
    return false
  }

  // Messages are translated when shown: after a language switch, show the ones on screen again in the new language.
  const form = useRef<{ state: { errors?: unknown[] }; validateForm: () => boolean } | null>(null)
  const shownIn = useRef(lang)
  useEffect(() => {
    if (shownIn.current === lang) return
    shownIn.current = lang
    if (form.current?.state.errors?.length) form.current.validateForm()
  }, [lang])

  if (!resolved.ready) {
    return <Skeleton className="h-24 rounded-md" />
  }

  return (
    // Capture runs before the form's own submit handler validates.
    <div className="contents" onSubmitCapture={() => (submitted.current = true)}>
    <ThemedForm
      ref={form as never}
      showErrorList="top"
      focusOnFirstError
      noHtml5Validate
      liveValidate="onBlur"
      // A choice's "const" must not become its default: otherwise the first option of every list is pre-selected and a
      // citizen could submit a value they never chose. Caller-supplied defaults ("default") still apply.
      experimental_defaultFormStateBehavior={{ constAsDefaults: 'never', ...props.experimental_defaultFormStateBehavior }}
      {...(props as Omit<FormProps, 'validator' | 'schema'>)}
      schema={resolved.schema}
      uiSchema={withUaePatterns(resolved.schema, translatedUi as UiSchema)}
      validator={validator}
      formContext={formContext}
      transformErrors={(errors) => localizeErrors(errors.filter((e) => shown(e.property)), lang)}
      onBlur={(id, value) => {
        visited.current.add(id)
        props.onBlur?.(id, value)
      }}
      onSubmit={(e) => onSubmit?.(e.formData as T, formContext.files, e as IChangeEvent<T>)}
      className={`flex flex-col gap-6 ${props.className ?? ''}`}
    />
    </div>
  )
}
