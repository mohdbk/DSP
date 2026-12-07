import type { ConditionMatch, ConditionOperator, ConditionStep, L, ProcessCondition, ProcessDefinition, ProcessStep, ProcessStepType, RestStep, TaskAssignment, TaskStep, TaskStepOutcome } from '@/shared'

/** Exit taken when a step's time-out passes (server StepPorts.TimedOut). Kept here: this module imports types only from @/shared. */
export const TIMED_OUT_PORT = 'TimedOut'

/** Exit taken when an external call fails (server StepPorts.Failed). */
export const FAILED_PORT = 'Failed'

/** One exit of a step: leaving through `port` continues at `target` (null = the process ends). */
export interface Transition {
  port: string
  target: string | null
}

/** Steps that can stop waiting after a time-out (and then leave through the TimedOut exit). */
export function hasTimeout(step: ProcessStep): step is Extract<ProcessStep, { type: 'payment' | 'task' | 'waitForResubmission' }> {
  return (step.type === 'payment' || step.type === 'task' || step.type === 'waitForResubmission') && !!step.timeout
}

/** The step's exits, in the same order and with the same port names as the server (StepPorts / outcome codes). */
export function transitionsOf(step: ProcessStep): Transition[] {
  const exits = baseTransitions(step)
  return hasTimeout(step) ? [...exits, { port: TIMED_OUT_PORT, target: step.onTimeout ?? null }] : exits
}

function baseTransitions(step: ProcessStep): Transition[] {
  switch (step.type) {
    case 'task':
      return step.outcomes.map((o) => ({ port: o.code, target: o.next ?? null }))
    case 'condition':
      return [
        { port: 'True', target: step.then ?? null },
        { port: 'False', target: step.else ?? null },
      ]
    case 'parallel':
      return step.branches.map((b) => ({ port: b.id, target: b.next ?? null }))
    case 'rest':
      return [
        { port: 'Done', target: step.next ?? null },
        { port: FAILED_PORT, target: step.onError ?? null },
      ]
    case 'join':
      return step.mode === 'vote'
        ? [
            { port: 'Approved', target: step.approved ?? null },
            { port: 'Rejected', target: step.rejected ?? null },
          ]
        : [{ port: 'Done', target: step.next ?? null }]
    default:
      return [{ port: 'Done', target: step.next ?? null }]
  }
}

/** Returns a copy of `step` whose exit `port` leads to `target`. */
export function withTransition(step: ProcessStep, port: string, target: string | null): ProcessStep {
  const next = target ?? null
  if (port === TIMED_OUT_PORT && hasTimeout(step)) return { ...step, onTimeout: next }
  switch (step.type) {
    case 'task':
      return { ...step, outcomes: step.outcomes.map((o) => (o.code === port ? { ...o, next } : o)) }
    case 'condition':
      return port === 'True' ? { ...step, then: next } : { ...step, else: next }
    case 'parallel':
      return { ...step, branches: step.branches.map((b) => (b.id === port ? { ...b, next } : b)) }
    case 'rest':
      return port === FAILED_PORT ? { ...step, onError: next } : { ...step, next }
    case 'join':
      return step.mode !== 'vote' ? { ...step, next } : port === 'Approved' ? { ...step, approved: next } : { ...step, rejected: next }
    default:
      return { ...step, next }
  }
}

function retarget(step: ProcessStep, map: (target: string) => string | null): ProcessStep {
  return transitionsOf(step).reduce((s, t) => (t.target ? withTransition(s, t.port, map(t.target)) : s), step)
}

/**
 * Sets a task step's assignment rule. The default (the queue) is omitted, so saved JSON stays clean; a rule that needs a
 * step keeps whatever step was chosen (the validator reports a missing one).
 */
export function withAssignment(step: TaskStep, assignment: TaskAssignment | null | undefined): TaskStep {
  const { assignment: _old, ...rest } = step
  if (!assignment || assignment.rule === 'queue') return rest
  return { ...rest, assignment: { rule: assignment.rule, step: assignment.step || null } }
}

/** Most conditions a condition step may test (server ProcessValidator). */
export const MAX_CONDITIONS = 10
export const FIELD_FACT = 'field'
export const TASK_OUTCOME_FACT = 'taskOutcome'
export const STEP_RESULT_FACT = 'stepResult'

/** Facts that test a step of the process (and keep its id in `step`). */
export function isStepFact(fact: string): boolean {
  return fact === TASK_OUTCOME_FACT || fact === STEP_RESULT_FACT
}

/** Paths offered for the answer of an external call ({ status, ok, body, error }). */
export const STEP_RESULT_PATHS = ['status', 'ok', 'error', 'body/']

/** Operators that compare with nothing (server ProcessFacts.NeedsValue). */
export function needsValue(operator: ConditionOperator): boolean {
  return operator !== 'isSet' && operator !== 'isNotSet'
}

/** The conditions a condition step tests, whichever shape it was saved in (a legacy single `condition` or `conditions`). */
export function conditionsOf(step: ConditionStep): ProcessCondition[] {
  if (step.conditions?.length) return step.conditions
  return step.condition ? [step.condition] : []
}

/** A condition with only the properties its fact and operator use (no `field` unless fact=field, no value for isSet…). */
export function cleanCondition(condition: ProcessCondition): ProcessCondition {
  const clean: ProcessCondition = { fact: condition.fact, operator: condition.operator }
  if (condition.fact === FIELD_FACT || condition.fact === STEP_RESULT_FACT) clean.field = condition.field ?? ''
  if (isStepFact(condition.fact) && condition.step) clean.step = condition.step
  if (needsValue(condition.operator)) clean.value = condition.value ?? ''
  return clean
}

/** Saves conditions in the list shape (`conditions` + `match`), dropping a legacy single `condition`. */
export function withConditions(step: ConditionStep, conditions: ProcessCondition[], match: ConditionMatch = step.match ?? 'all'): ConditionStep {
  const { condition: _legacy, conditions: _old, match: _match, ...rest } = step
  return { ...rest, conditions: conditions.map(cleanCondition), match }
}

/** Points conditions that test step `from` (task outcomes, external call answers) at `to` (or clears their step when `to` is null). */
function retargetConditions(step: ProcessStep, from: string, to: string | null): ProcessStep {
  if (step.type !== 'condition') return step
  const conditions = conditionsOf(step)
  if (!conditions.some((c) => isStepFact(c.fact) && c.step === from)) return step
  return withConditions(step, conditions.map((c) => (isStepFact(c.fact) && c.step === from ? { ...c, step: to } : c)))
}

/**
 * Sets the extra parts of an external call: a body only for post/put (dropped when empty), accepted statuses only when
 * some are given — so saved JSON stays clean.
 */
export function cleanRestStep(step: RestStep): RestStep {
  const { body, acceptStatuses, method, ...rest } = step
  const clean: RestStep = { ...rest, method: method ?? 'get' }
  if (clean.method !== 'get' && body && Object.keys(body).length > 0) clean.body = body
  if (acceptStatuses && acceptStatuses.length > 0) clean.acceptStatuses = acceptStatuses
  return clean
}

/** "404, 409" → [404, 409]; null when something is not a status between 400 and 599. */
export function parseStatuses(text: string): number[] | null {
  const parts = text.split(/[\s,]+/).filter(Boolean)
  const numbers = parts.map(Number)
  return numbers.every((n) => Number.isInteger(n) && n >= 400 && n <= 599) ? [...new Set(numbers)] : null
}

/** The {field:…}/{fact:…} placeholders of a path or body template. */
export function placeholdersOf(template: string): Array<{ kind: 'field' | 'fact'; name: string }> {
  return [...template.matchAll(/\{(field|fact):([^{}]*)\}/g)].map((m) => ({ kind: m[1] as 'field' | 'fact', name: m[2] }))
}

/**
 * Paths of the fields in a form's JSON Schema, slash-separated as conditions use them (e.g. "renewal/years"). Nested
 * objects contribute their fields; properties under if/then/else, allOf/anyOf/oneOf and dependencies count too.
 */
export function schemaFieldPaths(schema: unknown, prefix = ''): string[] {
  const paths = new Set<string>()
  const visit = (node: unknown, base: string) => {
    if (!node || typeof node !== 'object') return
    const n = node as Record<string, unknown>
    const props = n.properties
    if (props && typeof props === 'object') {
      for (const [key, child] of Object.entries(props as Record<string, unknown>)) {
        const path = base ? `${base}/${key}` : key
        const c = child as Record<string, unknown> | null
        if (c && typeof c === 'object' && (c.properties || c.allOf || c.oneOf || c.anyOf || c.then || c.else)) visit(c, path)
        else paths.add(path)
      }
    }
    for (const key of ['allOf', 'anyOf', 'oneOf']) if (Array.isArray(n[key])) for (const sub of n[key] as unknown[]) visit(sub, base)
    for (const key of ['if', 'then', 'else']) visit(n[key], base)
    if (n.dependencies && typeof n.dependencies === 'object') for (const sub of Object.values(n.dependencies as Record<string, unknown>)) visit(sub, base)
  }
  visit(schema, prefix)
  return [...paths].sort()
}

/** Points assignment rules that refer to `from` at `to` (or drops them when `to` is null). */
function retargetAssignment(step: ProcessStep, from: string, to: string | null): ProcessStep {
  if (step.type !== 'task' || step.assignment?.step !== from) return step
  return to === null ? withAssignment(step, null) : { ...step, assignment: { ...step.assignment, step: to } }
}

/** Renames a step and every reference to it (exits, a parallel step's join, assignment rules, task-outcome conditions, and the start step). */
export function renameStep(process: ProcessDefinition, from: string, to: string): ProcessDefinition {
  if (from === to) return process
  return {
    ...process,
    start: process.start === from ? to : process.start,
    steps: process.steps.map((s) => {
      const renamed = retargetConditions(retargetAssignment(retarget(s.id === from ? { ...s, id: to } : s, (t) => (t === from ? to : t)), from, to), from, to)
      return renamed.type === 'parallel' && renamed.join === from ? { ...renamed, join: to } : renamed
    }),
  }
}

/** Removes a step (a parallel step together with its join); exits that led to it now end the process. */
export function removeStep(process: ProcessDefinition, id: string): ProcessDefinition {
  const target = process.steps.find((s) => s.id === id)
  if (target?.type === 'parallel' && process.steps.some((s) => s.id === target.join)) return removeStep(removeStep(process, target.join), id)
  const steps = process.steps.filter((s) => s.id !== id).map((s) => retargetConditions(retargetAssignment(retarget(s, (t) => (t === id ? null : t)), id, null), id, null))
  return { ...process, steps, start: process.start === id ? (steps[0]?.id ?? '') : process.start }
}

export function replaceStep(process: ProcessDefinition, step: ProcessStep): ProcessDefinition {
  return { ...process, steps: process.steps.map((s) => (s.id === step.id ? step : s)) }
}

/** A unique kebab-case id such as `task-2`. */
export function uniqueStepId(process: ProcessDefinition, base: string): string {
  const slug = base.replace(/([a-z])([A-Z])/g, '$1-$2').toLowerCase()
  const taken = new Set(process.steps.map((s) => s.id))
  if (!taken.has(slug)) return slug
  for (let i = 2; ; i++) if (!taken.has(`${slug}-${i}`)) return `${slug}-${i}`
}

/** Starter content for a new step; texts are created in every language with `emptyL`, so the analyst fills them in. */
export function newStep(type: ProcessStepType, id: string, emptyL: () => L, outcome: (code: string) => TaskStepOutcome): ProcessStep {
  switch (type) {
    case 'status':
      return { type, id, status: 'UnderReview', next: null }
    case 'payment':
      return { type, id, next: null }
    case 'task':
      return { type, id, title: emptyL(), queue: 'officer', sla: { due: { amount: 3, unit: 'workingDays' } }, outcomes: [outcome('Approve'), outcome('Reject')] }
    case 'waitForResubmission':
      return { type, id, next: null }
    case 'notification':
      return { type, id, notificationType: 'General', title: emptyL(), body: emptyL(), next: null }
    case 'condition':
      return { type, id, conditions: [{ fact: 'fee', operator: 'greaterThan', value: '0' }], match: 'all', then: null, else: null }
    case 'parallel':
      return { type, id, join: `${id}-join`, branches: [{ id: 'branch-1', next: `${id}-join` }, { id: 'branch-2', next: `${id}-join` }] }
    case 'join':
      return { type, id, mode: 'all', next: null }
    case 'registry':
      return { type, id, action: 'issue', itemType: null, next: null }
    case 'wait':
      return { type, id, duration: { amount: 1, unit: 'workingDays' }, next: null }
    case 'rest':
      return { type, id, connector: '', method: 'get', path: '/', next: null, onError: null }
    case 'certificate':
      return { type, id, template: '', next: null }
  }
}

export const KEBAB = /^[a-z][a-z0-9]*(-[a-z0-9]+)*$/

/* ------------------------------------------------------------------ automatic layout */

export interface LaidOutNode {
  id: string
  layer: number
  slot: number
}

export interface LaidOutEdge {
  from: string
  to: string
  port: string
  /** Jumps back to an earlier step (a loop); drawn on the side. */
  back: boolean
}

export interface Layout {
  nodes: LaidOutNode[]
  edges: LaidOutEdge[]
  layers: number
  slots: number
}

/**
 * Top-to-bottom layered layout: forward edges point down, loop edges (back edges found by DFS from the start) go back up.
 * Each step sits on the layer after its deepest forward predecessor; unreachable steps are appended at the bottom.
 */
export function layout(process: ProcessDefinition): Layout {
  const byId = new Map(process.steps.map((s) => [s.id, s]))
  const exits = (id: string) => transitionsOf(byId.get(id)!).filter((t) => t.target && byId.has(t.target)) as Array<{ port: string; target: string }>

  const back = new Set<string>()
  const order: string[] = []
  const state = new Map<string, 'open' | 'done'>()
  const visit = (id: string) => {
    state.set(id, 'open')
    for (const t of exits(id)) {
      if (state.get(t.target) === 'open') back.add(`${id}>${t.target}`)
      else if (!state.has(t.target)) visit(t.target)
    }
    state.set(id, 'done')
    order.unshift(id) // reverse post-order = topological order of the forward graph
  }
  if (byId.has(process.start)) visit(process.start)
  for (const s of process.steps) if (!state.has(s.id)) visit(s.id)

  const layer = new Map<string, number>()
  for (const id of order) {
    if (!layer.has(id)) layer.set(id, 0)
    for (const t of exits(id)) {
      if (!back.has(`${id}>${t.target}`)) layer.set(t.target, Math.max(layer.get(t.target) ?? 0, layer.get(id)! + 1))
    }
  }

  const perLayer = new Map<number, string[]>()
  for (const id of order) {
    const l = layer.get(id)!
    perLayer.set(l, [...(perLayer.get(l) ?? []), id])
  }

  // Order each layer by where its arrows come from (the parent's position, then the exit's position), so a task's
  // first decision leads to the leftmost step and arrows don't cross.
  const slotOf = new Map<string, number>()
  for (const l of [...perLayer.keys()].sort((a, b) => a - b)) {
    const key = (id: string) => {
      for (const parent of order) {
        if (!slotOf.has(parent)) continue
        const index = exits(parent).findIndex((t) => t.target === id && !back.has(`${parent}>${id}`))
        if (index >= 0) return slotOf.get(parent)! * 100 + index
      }
      return Number.MAX_SAFE_INTEGER
    }
    const ids = [...perLayer.get(l)!].sort((a, b) => key(a) - key(b))
    perLayer.set(l, ids)
    ids.forEach((id, slot) => slotOf.set(id, slot))
  }

  const nodes: LaidOutNode[] = []
  for (const [l, ids] of perLayer) ids.forEach((id, slot) => nodes.push({ id, layer: l, slot }))

  const edges: LaidOutEdge[] = process.steps.flatMap((s) =>
    exits(s.id).map((t) => ({ from: s.id, to: t.target, port: t.port, back: back.has(`${s.id}>${t.target}`) })),
  )

  return {
    nodes,
    edges,
    layers: Math.max(0, ...nodes.map((n) => n.layer)) + 1,
    slots: Math.max(1, ...[...perLayer.values()].map((ids) => ids.length)),
  }
}
