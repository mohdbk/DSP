/**
 * Client-side search text normalisation, identical in effect to the backend's SearchNormalizer
 * (src/Platform/Dsp.Platform.Domain/Text/SearchNormalizer.cs): strips diacritics/harakat and tatweel, unifies
 * alef (أ إ آ ٱ → ا), ya (ى ئ → ي), ta marbuta (ة → ه), waw hamza (ؤ → و), maps Arabic-Indic and Persian digits,
 * lower-cases. It also keeps a map back to the original string so matches can be highlighted.
 */

const MARK = /\p{Mn}/u
const MAP: Record<string, string> = { 'أ': 'ا', 'إ': 'ا', 'آ': 'ا', 'ٱ': 'ا', 'ى': 'ي', 'ئ': 'ي', 'ة': 'ه', 'ؤ': 'و' }

export interface Normalized {
  text: string
  /** For each UTF-16 unit of `text`, the index of the source character in the original string. */
  map: number[]
}

function mapChar(c: string): string {
  if (MAP[c]) return MAP[c]
  const code = c.charCodeAt(0)
  if (code >= 0x0660 && code <= 0x0669) return String(code - 0x0660)
  if (code >= 0x06f0 && code <= 0x06f9) return String(code - 0x06f0)
  return c.toLowerCase()
}

export function normalizeWithMap(value: string): Normalized {
  let text = ''
  const map: number[] = []
  for (let i = 0; i < value.length; i++) {
    // Decompose: أ → ا + hamza mark, é → e + accent; marks and tatweel are dropped.
    for (const c of value[i].normalize('NFD')) {
      if (MARK.test(c) || c === 'ـ') continue
      const out = mapChar(c)
      for (const o of out) {
        text += o
        map.push(i)
      }
    }
  }
  return { text, map }
}

export function normalize(value: string | null | undefined): string {
  return value ? normalizeWithMap(value).text.replace(/\s+/g, ' ').trim() : ''
}

/** Query → normalised tokens (whitespace separated). */
export function tokenize(query: string): string[] {
  return normalize(query).split(' ').filter(Boolean)
}

/** Source ranges [start, end) in `value` where any token occurs (merged, sorted). */
export function matchRanges(value: string, tokens: string[]): Array<[number, number]> {
  if (!tokens.length || !value) return []
  const { text, map } = normalizeWithMap(value)
  const ranges: Array<[number, number]> = []
  for (const token of tokens) {
    let from = 0
    for (;;) {
      const at = text.indexOf(token, from)
      if (at < 0) break
      ranges.push([map[at], map[at + token.length - 1] + 1])
      from = at + token.length
    }
  }
  ranges.sort((a, b) => a[0] - b[0])
  const merged: Array<[number, number]> = []
  for (const r of ranges) {
    const last = merged.at(-1)
    if (last && r[0] <= last[1]) last[1] = Math.max(last[1], r[1])
    else merged.push([...r])
  }
  return merged
}

/** Normalised and without spaces, so "trade mark" and "trademark" compare equal (topic suggestions, local matching). */
export function normalizeSearch(value: string | null | undefined): string {
  return normalize(value).replace(/\s+/g, '')
}
