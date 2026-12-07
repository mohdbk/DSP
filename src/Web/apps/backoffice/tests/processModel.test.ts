// Run with: npm test -w @dsp/backoffice  (Node's built-in test runner; Node strips the TypeScript types)
import assert from 'node:assert/strict'
import { test } from 'node:test'
import { cleanCondition, cleanRestStep, conditionsOf, layout, newStep, parseStatuses, placeholdersOf, removeStep, renameStep, replaceStep, schemaFieldPaths, transitionsOf, uniqueStepId, withAssignment, withConditions, withTransition } from '../src/pages/studio/processModel.ts'
import { processFromTemplate } from '../src/pages/studio/templates.ts'

const standard = () => processFromTemplate('standard', 'standard-approval', { en: 'Standard approval', ar: 'الموافقة القياسية' })

test('transitions use the server port names', () => {
  const p = standard()
  const ports = (id: string) => transitionsOf(p.steps.find((s) => s.id === id)!).map((t) => t.port)
  assert.deepEqual(ports('fee-due'), ['True', 'False'])
  assert.deepEqual(ports('review'), ['Approve', 'Reject', 'ReturnForCorrection'])
  assert.deepEqual(ports('pay'), ['Done'])
})

test('withTransition changes one exit only', () => {
  const review = standard().steps.find((s) => s.id === 'review')!
  const changed = withTransition(review, 'Reject', null)
  assert.deepEqual(transitionsOf(changed).map((t) => t.target), ['approved', null, 'returned'])
})

test('renaming a step updates every reference and the start', () => {
  const p = renameStep(renameStep(standard(), 'under-review', 'officer-review-status'), 'fee-due', 'check-fee')
  assert.equal(p.start, 'check-fee')
  const targets = p.steps.flatMap((s) => transitionsOf(s).map((t) => t.target))
  assert.ok(!targets.includes('under-review'))
  assert.equal(targets.filter((t) => t === 'officer-review-status').length, 3) // from condition, payment and the loop back
})

test('removing a step makes exits that led to it end the process', () => {
  const p = removeStep(standard(), 'approved')
  const review = p.steps.find((s) => s.id === 'review')!
  assert.equal(transitionsOf(review)[0].target, null)
  assert.equal(p.steps.length, 8)
})

test('removing the start step picks another start', () => {
  const p = removeStep(standard(), 'fee-due')
  assert.equal(p.start, 'pending-payment')
})

test('unique ids get a numeric suffix', () => {
  assert.equal(uniqueStepId(standard(), 'review'), 'review-2')
  assert.equal(uniqueStepId(standard(), 'waitForResubmission'), 'wait-for-resubmission')
})

test('layout puts the start on top, flows down and marks the correction loop as a back edge', () => {
  const g = layout(standard())
  const layer = (id: string) => g.nodes.find((n) => n.id === id)!.layer
  assert.equal(layer('fee-due'), 0)
  assert.ok(layer('under-review') > layer('pay'), 'under-review sits below the payment branch it merges')
  assert.ok(layer('review') > layer('under-review'))
  const back = g.edges.filter((e) => e.back)
  assert.deepEqual(back.map((e) => `${e.from}>${e.to}`), ['wait-resubmission>under-review'])
  assert.equal(g.nodes.length, 9)
})

test('layout tolerates unreachable steps and dangling targets', () => {
  const p = standard()
  p.steps.push({ type: 'status', id: 'orphan', status: 'Approved', next: 'nowhere' })
  const g = layout(p)
  assert.ok(g.nodes.some((n) => n.id === 'orphan'))
  assert.ok(!g.edges.some((e) => e.to === 'nowhere'))
})

test('parallel steps expose one exit per branch; renaming the join updates the parallel step; deleting removes both', () => {
  const p = standard()
  p.steps.push(
    { type: 'parallel', id: 'split', join: 'merge', branches: [{ id: 'legal', next: 'merge' }, { id: 'finance', next: 'merge' }] },
    { type: 'join', id: 'merge', mode: 'vote', approveOutcomes: ['Approve'], approved: 'approved', rejected: 'rejected' },
  )
  const split = p.steps.find((s) => s.id === 'split')!
  assert.deepEqual(transitionsOf(split).map((t) => t.port), ['legal', 'finance'])
  assert.deepEqual(transitionsOf(p.steps.find((s) => s.id === 'merge')!).map((t) => t.port), ['Approved', 'Rejected'])

  const renamed = renameStep(p, 'merge', 'decide')
  const renamedSplit = renamed.steps.find((s) => s.id === 'split')
  assert.ok(renamedSplit?.type === 'parallel' && renamedSplit.join === 'decide')
  assert.deepEqual(transitionsOf(renamedSplit!).map((t) => t.target), ['decide', 'decide'])

  const removed = removeStep(p, 'split')
  assert.ok(!removed.steps.some((s) => s.id === 'split' || s.id === 'merge'))
})

test('registry steps start as an issue step with a single Done exit that can be rewired and renamed', () => {
  const p = standard()
  const step = newStep('registry', uniqueStepId(p, 'registry'), () => ({ en: '', ar: '' }), (code) => ({ code, label: { en: code, ar: code } }))
  assert.equal(step.type, 'registry')
  assert.equal(step.type === 'registry' && step.action, 'issue')
  assert.deepEqual(transitionsOf(step), [{ port: 'Done', target: null }])

  const wired = { ...p, steps: [...p.steps, withTransition(step, 'Done', 'approved')] }
  const renamed = renameStep(wired, 'approved', 'final-approved')
  assert.equal(transitionsOf(renamed.steps.find((s) => s.id === 'registry')!)[0].target, 'final-approved')
  const removed = removeStep(renamed, 'final-approved')
  assert.equal(transitionsOf(removed.steps.find((s) => s.id === 'registry')!)[0].target, null)
})

test('the licence template issues the item and tells the holder before approving', () => {
  const p = processFromTemplate('licence', 'licence', { en: 'Licence', ar: 'رخصة' })
  const review = p.steps.find((s) => s.id === 'review')!
  assert.equal(transitionsOf(review).find((t) => t.port === 'Approve')!.target, 'issue-licence')
  const issue = p.steps.find((s) => s.id === 'issue-licence')!
  assert.equal(issue.type, 'registry')
  assert.deepEqual(transitionsOf(issue), [{ port: 'Done', target: 'notify-holder' }])
  assert.deepEqual(transitionsOf(p.steps.find((s) => s.id === 'notify-holder')!), [{ port: 'Done', target: 'approved' }])
})

test('a time-out adds a TimedOut exit that can be rewired, renamed and removed', () => {
  const p = processFromTemplate('timed', 'timed', { en: 'Timed', ar: 'مؤقت' })
  const pay = p.steps.find((s) => s.id === 'pay')!
  assert.deepEqual(transitionsOf(pay), [{ port: 'Done', target: 'under-review' }, { port: 'TimedOut', target: 'cancelled' }])
  assert.deepEqual(transitionsOf(p.steps.find((s) => s.id === 'review')!).map((t) => t.port), ['Approve', 'Reject', 'ReturnForCorrection'])
  assert.equal(transitionsOf(p.steps.find((s) => s.id === 'wait-resubmission')!)[1].target, 'cancelled')

  const rewired = withTransition(pay, 'TimedOut', 'rejected')
  assert.equal(rewired.type === 'payment' && rewired.onTimeout, 'rejected')
  const renamed = renameStep(p, 'cancelled', 'cancel-unpaid')
  assert.equal(transitionsOf(renamed.steps.find((s) => s.id === 'pay')!)[1].target, 'cancel-unpaid')
  const removed = removeStep(renamed, 'cancel-unpaid')
  assert.equal(transitionsOf(removed.steps.find((s) => s.id === 'pay')!)[1].target, null) // still timed out, now ends the process

  const noTimeout = { ...pay, timeout: null }
  assert.deepEqual(transitionsOf(noTimeout).map((t) => t.port), ['Done'])
})

test('a wait step has one exit and a working-day default', () => {
  const step = newStep('wait', 'cooling-off', () => ({ en: '', ar: '' }), (code) => ({ code, label: { en: code, ar: code } }))
  assert.equal(step.type, 'wait')
  assert.deepEqual(step.type === 'wait' && step.duration, { amount: 1, unit: 'workingDays' })
  assert.deepEqual(transitionsOf(step), [{ port: 'Done', target: null }])
})

test('new tasks get a working-day SLA instead of hours', () => {
  const task = newStep('task', 'review', () => ({ en: '', ar: '' }), (code) => ({ code, label: { en: code, ar: code } }))
  assert.ok(task.type === 'task' && task.sla?.due.unit === 'workingDays' && task.dueInHours === undefined)
})

test('the queue rule is omitted from the saved step; other rules keep their step', () => {
  const review = standard().steps.find((s) => s.id === 'review')!
  assert.ok(review.type === 'task')
  const same = withAssignment(review, { rule: 'sameOfficerAs', step: 'review' })
  assert.deepEqual(same.assignment, { rule: 'sameOfficerAs', step: 'review' })
  const back = withAssignment(same, { rule: 'queue', step: 'review' })
  assert.ok(!('assignment' in back))
  assert.ok(!('assignment' in withAssignment(same, null)))
  assert.deepEqual(withAssignment(review, { rule: 'leaderOf', step: '' }).assignment, { rule: 'leaderOf', step: null })
})

test('renaming or removing a step updates assignment rules that refer to it', () => {
  const p = standard()
  const review = p.steps.find((s) => s.id === 'review')!
  assert.ok(review.type === 'task')
  const withRule = replaceStep(p, withAssignment(review, { rule: 'sameOfficerAs', step: 'review' }))
  const renamed = renameStep(withRule, 'review', 'officer-review').steps.find((s) => s.id === 'officer-review')!
  assert.ok(renamed.type === 'task')
  assert.deepEqual(renamed.assignment, { rule: 'sameOfficerAs', step: 'officer-review' })

  const extra = newStep('task', 'second-review', () => ({ en: '', ar: '' }), (code) => ({ code, label: { en: code, ar: code } }))
  assert.ok(extra.type === 'task')
  const two = { ...withRule, steps: [...withRule.steps, withAssignment(extra, { rule: 'leaderOf', step: 'review' })] }
  const after = removeStep(two, 'review').steps.find((s) => s.id === 'second-review')!
  assert.ok(after.type === 'task' && !('assignment' in after))
})

test('a legacy single condition becomes a one-element list when edited', () => {
  const legacy = { type: 'condition' as const, id: 'check', condition: { fact: 'fee', operator: 'greaterThan' as const, value: '0' }, then: 'a', else: null }
  assert.deepEqual(conditionsOf(legacy), [legacy.condition])
  const edited = withConditions(legacy, [...conditionsOf(legacy), { fact: 'field', operator: 'greaterThan', field: 'renewal/years', value: '1' }], 'any')
  assert.ok(!('condition' in edited))
  assert.deepEqual(edited.conditions, [{ fact: 'fee', operator: 'greaterThan', value: '0' }, { fact: 'field', operator: 'greaterThan', field: 'renewal/years', value: '1' }])
  assert.equal(edited.match, 'any')
  assert.equal(edited.then, 'a')
})

test('conditions keep only the properties their fact and operator use', () => {
  assert.deepEqual(cleanCondition({ fact: 'field', operator: 'isSet', field: 'licence/number', value: 'x', step: 'review' }), { fact: 'field', operator: 'isSet', field: 'licence/number' })
  assert.deepEqual(cleanCondition({ fact: 'taskOutcome', operator: 'equal', step: 'review', field: 'a', value: 'Approve' }), { fact: 'taskOutcome', operator: 'equal', step: 'review', value: 'Approve' })
  assert.deepEqual(cleanCondition({ fact: 'fee', operator: 'equal', field: 'a', step: 'b', value: null }), { fact: 'fee', operator: 'equal', value: '' })
  const fresh = newStep('condition', 'c', () => ({ en: '', ar: '' }), (code) => ({ code, label: { en: code, ar: code } }))
  assert.ok(fresh.type === 'condition' && !('condition' in fresh) && fresh.match === 'all' && fresh.conditions?.length === 1)
})

test('renaming or removing a task step updates task-outcome conditions', () => {
  const base = standard()
  const check = { type: 'condition' as const, id: 'outcome-check', conditions: [{ fact: 'taskOutcome', operator: 'equal' as const, step: 'review', value: 'Approve' }, { fact: 'fee', operator: 'greaterThan' as const, value: '0' }], match: 'all' as const, then: null, else: null }
  const p = { ...base, steps: [...base.steps, check] }
  const renamed = renameStep(p, 'review', 'officer-review').steps.find((s) => s.id === 'outcome-check')!
  assert.ok(renamed.type === 'condition')
  assert.equal(renamed.conditions![0].step, 'officer-review')
  assert.deepEqual(renamed.conditions![1], { fact: 'fee', operator: 'greaterThan', value: '0' })
  const removed = removeStep(p, 'review').steps.find((s) => s.id === 'outcome-check')!
  assert.ok(removed.type === 'condition' && !('step' in removed.conditions![0]))
})

test('form field paths come from the schema, including nested and conditional properties', () => {
  const schema = {
    type: 'object',
    properties: { renewal: { type: 'object', properties: { years: { type: 'integer' }, reason: { type: 'string' } } }, established: { type: 'boolean' }, activities: { type: 'array', items: { type: 'string' } } },
    if: { properties: { established: { const: true } } },
    then: { properties: { licenceIssueDate: { type: 'string' } } },
    else: { properties: { initialApprovalNumber: { type: 'string' } } },
  }
  assert.deepEqual(schemaFieldPaths(schema), ['activities', 'established', 'initialApprovalNumber', 'licenceIssueDate', 'renewal/reason', 'renewal/years'])
})

/* ---- external calls ("rest" steps) */

const withCall = () => {
  const p = standard()
  const call = { type: 'rest' as const, id: 'check-licence', connector: 'licensing', method: 'get' as const, path: '/licences/{field:licence/number}', next: 'review', onError: 'under-review' }
  const check = {
    type: 'condition' as const,
    id: 'licence-ok',
    conditions: [{ fact: 'stepResult', operator: 'equal' as const, step: 'check-licence', field: 'body/active', value: 'true' }],
    match: 'all' as const,
    then: 'review',
    else: null,
  }
  return { ...p, steps: [...p.steps, call, check] }
}

test('a new external call has both exits open and the server port names', () => {
  const step = newStep('rest', 'call', () => ({ en: '', ar: '' }), () => ({ code: 'x', label: { en: '', ar: '' } }))
  assert.deepEqual(step, { type: 'rest', id: 'call', connector: '', method: 'get', path: '/', next: null, onError: null })
  assert.deepEqual(transitionsOf(step), [{ port: 'Done', target: null }, { port: 'Failed', target: null }])
  assert.deepEqual(transitionsOf(withTransition(step, 'Failed', 'manual')), [{ port: 'Done', target: null }, { port: 'Failed', target: 'manual' }])
})

test('renaming or removing steps updates the exits of an external call and conditions on its answer', () => {
  const renamed = renameStep(renameStep(withCall(), 'under-review', 'manual-check'), 'check-licence', 'licence-lookup')
  const call = renamed.steps.find((s) => s.id === 'licence-lookup')!
  assert.equal(call.type === 'rest' && call.onError, 'manual-check')
  const check = renamed.steps.find((s) => s.id === 'licence-ok')!
  assert.equal(check.type === 'condition' && conditionsOf(check)[0].step, 'licence-lookup')

  const removed = removeStep(withCall(), 'check-licence')
  const after = removed.steps.find((s) => s.id === 'licence-ok')!
  assert.equal(after.type === 'condition' && conditionsOf(after)[0].step, undefined) // cleared: the validator flags it
  const onError = removeStep(withCall(), 'under-review').steps.find((s) => s.id === 'check-licence')!
  assert.equal(onError.type === 'rest' && onError.onError, null)
})

test('external calls and answer conditions save clean JSON', () => {
  const base = { type: 'rest' as const, id: 'c', connector: 'x', path: '/a', next: null, onError: 'm' }
  assert.deepEqual(cleanRestStep({ ...base, method: 'get', body: { a: 1 }, acceptStatuses: [] }), { ...base, method: 'get' })
  assert.deepEqual(cleanRestStep({ ...base, method: 'post', body: { a: '{field:n}' }, acceptStatuses: [404] }), { ...base, method: 'post', body: { a: '{field:n}' }, acceptStatuses: [404] })
  assert.deepEqual(cleanRestStep({ ...base, method: 'put', body: {} }), { ...base, method: 'put' })
  assert.deepEqual(cleanCondition({ fact: 'stepResult', operator: 'isSet', step: 'c', field: 'body/licence', value: 'x' }), { fact: 'stepResult', operator: 'isSet', step: 'c', field: 'body/licence' })
  assert.deepEqual(parseStatuses('404, 409 404'), [404, 409])
  assert.equal(parseStatuses('200'), null)
  assert.deepEqual(parseStatuses(''), [])
  assert.deepEqual(placeholdersOf('/x/{field:a/b}?r={fact:referenceNumber}'), [{ kind: 'field', name: 'a/b' }, { kind: 'fact', name: 'referenceNumber' }])
})

test('certificate steps start without a layout and have one exit that follows renames and removals', () => {
  const step = newStep('certificate', 'issue-certificate', () => ({ en: '', ar: '' }), (code) => ({ code, label: { en: code, ar: code } }))
  assert.deepEqual(step, { type: 'certificate', id: 'issue-certificate', template: '', next: null })
  assert.deepEqual(transitionsOf(step), [{ port: 'Done', target: null }])
  const p = standard()
  const wired = { ...p, steps: [...p.steps, { ...step, template: 'licence-certificate', next: 'approved' }] }
  const renamed = renameStep(wired, 'approved', 'final-approved')
  const cert = renamed.steps.find((s) => s.id === 'issue-certificate')!
  assert.equal(cert.type === 'certificate' && cert.next, 'final-approved')
  const removed = removeStep(renamed, 'final-approved').steps.find((s) => s.id === 'issue-certificate')!
  assert.equal(removed.type === 'certificate' && removed.next, null)
})
