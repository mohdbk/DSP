/** Renders an item's JSON data as label / value rows (nested values as compact JSON). */
export function flattenData(data: Record<string, unknown>, prefix = ''): Array<{ key: string; value: string }> {
  return Object.entries(data ?? {}).flatMap(([k, v]) => {
    const key = prefix ? `${prefix}.${k}` : k
    if (v !== null && typeof v === 'object' && !Array.isArray(v)) return flattenData(v as Record<string, unknown>, key)
    return [{ key, value: Array.isArray(v) ? v.map((x) => (typeof x === 'object' ? JSON.stringify(x) : String(x))).join(', ') : v === null || v === undefined ? '' : String(v) }]
  })
}

/** "certificate.graduationDate" → "Certificate › Graduation date": readable when no form is known for the data. */
export function humanizeKey(key: string): string {
  return key
    .split('.')
    .map((part) => {
      const words = part.replace(/([a-z0-9])([A-Z])/g, '$1 $2').replace(/[_-]+/g, ' ').trim().toLowerCase()
      return words.charAt(0).toUpperCase() + words.slice(1)
    })
    .join(' › ')
}

/** ISO dates and timestamps in a data value (shown localized). */
export const isoDate = /^\d{4}-\d{2}-\d{2}(T[\d:.]+(Z|[+-]\d{2}:?\d{2})?)?$/
