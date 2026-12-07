import type { ApiError } from '../api/client'
import type { ConditionOperator, SubmissionRule } from '../api/types'

/**
 * The service's terms, checked in the browser before an application is submitted so the citizen hears at once what
 * stops it. The server checks the same rules again (Dsp.Platform.Domain.Conditions); this mirrors its comparisons:
 * numbers numerically, dates (yyyy-MM-dd) by date, otherwise text (equal case-insensitive, ordering by character).
 */

interface Actual {
  text?: string
  items?: string[]
}

const NUMBER = /^\s*[+-]?(\d{1,3}(,\d{3})+|\d+)?(\.\d+)?\s*$/
const DATE = /^\d{4}-\d{2}-\d{2}$/

function asText(v: unknown): string {
  if (typeof v === 'string') return v
  if (typeof v === 'boolean') return v ? 'true' : 'false'
  if (typeof v === 'number') return String(v)
  return JSON.stringify(v)
}

/** The value at a slash-separated path of the form data. */
export function valueAt(data: unknown, path: string): Actual {
  let node: unknown = data
  for (const segment of path.split('/')) {
    node = node && typeof node === 'object' && !Array.isArray(node) ? (node as Record<string, unknown>)[segment] : undefined
  }
  if (node === undefined || node === null) return {}
  if (Array.isArray(node)) return { items: node.filter((i) => i !== null && i !== undefined).map(asText) }
  return { text: asText(node) }
}

function toNumber(s: string): number | undefined {
  return NUMBER.test(s) && /\d/.test(s) ? Number(s.replace(/,/g, '').trim()) : undefined
}

function toDate(s: string): number | undefined {
  if (!DATE.test(s)) return undefined
  const t = Date.parse(`${s}T00:00:00Z`)
  return Number.isNaN(t) || new Date(t).toISOString().slice(0, 10) !== s ? undefined : t
}

const isSet = (a: Actual) => (a.text !== undefined && a.text.trim() !== '') || (a.items?.length ?? 0) > 0

export function evaluateCondition(actual: Actual, op: ConditionOperator, expected?: string | null): boolean {
  const b = (expected ?? '').trim()
  switch (op) {
    case 'isSet':
      return isSet(actual)
    case 'isNotSet':
      return !isSet(actual)
    case 'contains':
      if (actual.items) return actual.items.some((i) => i.toUpperCase() === b.toUpperCase())
      return actual.text !== undefined && b.length > 0 && actual.text.toUpperCase().includes(b.toUpperCase())
  }
  if (actual.text === undefined) return op === 'notEqual' && !actual.items && (expected ?? '') !== ''
  const a = actual.text
  let comparison: number
  const x = toNumber(a)
  const y = toNumber(b)
  const d1 = toDate(a)
  const d2 = toDate(b)
  if (x !== undefined && y !== undefined) comparison = Math.sign(x - y)
  else if (d1 !== undefined && d2 !== undefined) comparison = Math.sign(d1 - d2)
  else if (op === 'equal' || op === 'notEqual') {
    const equal = a.trim().toUpperCase() === b.toUpperCase()
    return op === 'equal' ? equal : !equal
  } else {
    const t = a.trim()
    comparison = t < b ? -1 : t > b ? 1 : 0
  }
  switch (op) {
    case 'equal':
      return comparison === 0
    case 'notEqual':
      return comparison !== 0
    case 'greaterThan':
      return comparison > 0
    case 'greaterThanOrEqual':
      return comparison >= 0
    case 'lessThan':
      return comparison < 0
    case 'lessThanOrEqual':
      return comparison <= 0
    default:
      return false
  }
}

/** The positions of the rules `data` does not meet. */
export function failedRules(rules: SubmissionRule[] | null | undefined, data: unknown): number[] {
  const out: number[] = []
  ;(rules ?? []).forEach((rule, i) => {
    const results = rule.conditions.map((c) => evaluateCondition(valueAt(data, c.field), c.operator, c.value))
    const holds = rule.match === 'any' ? results.some(Boolean) : results.every(Boolean)
    if (!holds) out.push(i)
  })
  return out
}

/** The failed rules the server reported (problem code "Applications.RulesNotMet"), or undefined for any other error. */
export function failedRulesOf(error: unknown): number[] | undefined {
  const problem = (error as ApiError | undefined)?.problem as { code?: string; failedRules?: unknown } | undefined
  return problem?.code === 'Applications.RulesNotMet' && Array.isArray(problem.failedRules) ? problem.failedRules.filter((i): i is number => typeof i === 'number') : undefined
}

export interface RuleProblem {
  /** One message per failed rule, in the order of the rules. */
  messages: string[]
  /** Field errors for a JSON Schema form (react-jsonschema-form extraErrors), beside the fields each rule tests. */
  errorSchema: Record<string, unknown>
}

/** Messages and field errors for the failed rules; `text` picks the message in the reader's language. */
export function ruleProblem(rules: SubmissionRule[], failed: number[], text: (message: SubmissionRule['message']) => string): RuleProblem {
  const errorSchema: Record<string, unknown> = {}
  const messages: string[] = []
  for (const index of failed) {
    const rule = rules[index]
    if (!rule) continue
    const message = text(rule.message)
    messages.push(message)
    for (const field of new Set(rule.conditions.map((c) => c.field))) {
      let node = errorSchema as Record<string, unknown>
      for (const part of field.split('/').filter(Boolean)) node = (node[part] ??= {}) as Record<string, unknown>
      const errors = (node.__errors ??= []) as string[]
      if (!errors.includes(message)) errors.push(message)
    }
  }
  return { messages, errorSchema }
}
