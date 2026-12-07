import type { RJSFValidationError, UiSchema } from '@rjsf/utils'

/** Language code, e.g. 'ar', 'en', 'ur'. */
export type FormLanguage = string

const LANG_KEY = /^[a-z]{2,3}(-[A-Za-z0-9]{2,8})?$/

/** A UI-schema value shaped as a language map: { "ar": "…", "en": "…", … }. */
function isLocalized(value: unknown): value is Record<string, unknown> {
  if (!value || typeof value !== 'object' || Array.isArray(value)) return false
  const keys = Object.keys(value)
  return keys.length > 0 && keys.every((k) => LANG_KEY.test(k))
}

function pickLang(value: Record<string, unknown>, lang: string, fallback: string): unknown {
  return value[lang] ?? value[fallback] ?? value.en ?? Object.values(value).find((v) => v !== undefined && v !== '')
}

/**
 * Resolves the bilingual UI-schema convention for the current language:
 *   "ui:title": { "en": "...", "ar": "..." }
 *   "ui:description" / "ui:placeholder" / "ui:help": { "en", "ar" }
 *   "ui:enumNames": { "en": [...], "ar": [...] }
 *   "ui:submitButtonOptions": { "submitText": { "en", "ar" } }
 * Any `ui:*` value (also inside `ui:options`) shaped as a language map is replaced by the value for
 * `lang` (then the fallback language, then English, then the first value). Nested field UI schemas are walked recursively.
 */
export function translateUiSchema<T extends UiSchema | undefined>(uiSchema: T, lang: FormLanguage, fallback: FormLanguage = 'en'): T {
  if (!uiSchema) return uiSchema
  const resolve = (value: unknown, inUiKey: boolean): unknown => {
    if (inUiKey && isLocalized(value)) return pickLang(value, lang, fallback)
    if (Array.isArray(value)) return value.map((v) => resolve(v, inUiKey))
    if (value && typeof value === 'object') {
      const out: Record<string, unknown> = {}
      for (const [k, v] of Object.entries(value)) out[k] = resolve(v, inUiKey || k.startsWith('ui:'))
      return out
    }
    return value
  }
  // Top-level keys that are field names are not ui:* keys, so only ui:* subtrees get translated.
  const out: Record<string, unknown> = {}
  for (const [k, v] of Object.entries(uiSchema)) out[k] = resolve(v, k.startsWith('ui:'))
  return out as T
}

/** Validation messages per language; languages without a table fall back to English. */
const messages: Record<string, Record<string, (p: Record<string, unknown>) => string>> = {
  en: {
    required: () => 'This field is required',
    minLength: (p) => `Enter at least ${p.limit} characters`,
    maxLength: (p) => `Enter no more than ${p.limit} characters`,
    minimum: (p) => `Enter a value of ${p.limit} or more`,
    maximum: (p) => `Enter a value of ${p.limit} or less`,
    exclusiveMinimum: (p) => `Enter a value greater than ${p.limit}`,
    exclusiveMaximum: (p) => `Enter a value less than ${p.limit}`,
    pattern: () => 'Enter a value in the correct format',
    format: (p) => (p.format === 'email' ? 'Enter a valid email address' : p.format === 'date' ? 'Enter a valid date' : 'Enter a value in the correct format'),
    type: (p) => (p.type === 'number' || p.type === 'integer' ? 'Enter a number' : 'Enter a valid value'),
    enum: () => 'Select one of the options',
    const: () => 'Enter the expected value',
    minItems: (p) => `Add at least ${p.limit} item(s)`,
    maxItems: (p) => `Add no more than ${p.limit} item(s)`,
  },
  ar: {
    required: () => 'هذا الحقل إلزامي',
    minLength: (p) => `أدخل ${p.limit} أحرف على الأقل`,
    maxLength: (p) => `أدخل ${p.limit} حرفاً كحد أقصى`,
    minimum: (p) => `أدخل قيمة تساوي ${p.limit} أو أكثر`,
    maximum: (p) => `أدخل قيمة تساوي ${p.limit} أو أقل`,
    exclusiveMinimum: (p) => `أدخل قيمة أكبر من ${p.limit}`,
    exclusiveMaximum: (p) => `أدخل قيمة أقل من ${p.limit}`,
    pattern: () => 'أدخل القيمة بالصيغة الصحيحة',
    format: (p) => (p.format === 'email' ? 'أدخل بريداً إلكترونياً صحيحاً' : p.format === 'date' ? 'أدخل تاريخاً صحيحاً' : 'أدخل القيمة بالصيغة الصحيحة'),
    type: (p) => (p.type === 'number' || p.type === 'integer' ? 'أدخل رقماً' : 'أدخل قيمة صحيحة'),
    enum: () => 'اختر أحد الخيارات',
    const: () => 'أدخل القيمة المتوقعة',
    minItems: (p) => `أضف ${p.limit} عنصر على الأقل`,
    maxItems: (p) => `أضف ${p.limit} عناصر كحد أقصى`,
  },
}

/** Localises ajv validation messages (used as RJSF `transformErrors`). */
export function localizeErrors(errors: RJSFValidationError[], lang: FormLanguage): RJSFValidationError[] {
  return errors.map((error) => {
    const fn = error.name ? (messages[lang] ?? messages.en)[error.name] : undefined
    if (!fn) return error
    const message = fn((error.params ?? {}) as Record<string, unknown>)
    const label = (error as RJSFValidationError & { title?: string }).title
    return { ...error, message, stack: label ? `${label}: ${message}` : message }
  })
}
