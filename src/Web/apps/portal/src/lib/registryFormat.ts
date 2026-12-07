import { useLocale } from '@dsp/shared'

/** "dataKey" / "data_key" → "Data key" for item data shown as key/value (the data has no schema). */
export function humanizeKey(key: string): string {
  const spaced = key.replace(/[_-]+/g, ' ').replace(/([a-z0-9])([A-Z])/g, '$1 $2').trim()
  return spaced ? spaced[0].toUpperCase() + spaced.slice(1).toLowerCase() : key
}

/** Display text for one data value (arrays as lists, objects flattened one level, booleans localised). */
export function useDataValue() {
  const { t } = useLocale()
  const format = (value: unknown): string => {
    if (value === null || value === undefined || value === '') return t('common.noValue')
    if (typeof value === 'boolean') return value ? t('registryX.yes') : t('registryX.no')
    if (Array.isArray(value)) return value.map(format).join(', ')
    if (typeof value === 'object') {
      return Object.entries(value as Record<string, unknown>)
        .map(([k, v]) => `${humanizeKey(k)}: ${format(v)}`)
        .join(' · ')
    }
    return String(value)
  }
  return format
}

/** Localised pair from two plain inputs (forms ask for the English and Arabic names separately). */
export function bilingual(en?: string, ar?: string): Record<string, string> {
  const out: Record<string, string> = {}
  if (en?.trim()) out.en = en.trim()
  if (ar?.trim()) out.ar = ar.trim()
  return out
}

/** Comma- or line-separated text → trimmed, de-duplicated list. */
export function splitList(text?: string): string[] {
  return [...new Set((text ?? '').split(/[,\n،]/).map((s) => s.trim()).filter(Boolean))]
}
