// Studio undo / redo history.
import assert from 'node:assert/strict'
import { test } from 'node:test'
import { emptyHistory, record, redo, undo } from '../src/pages/studio/undoStack.ts'

test('undo walks back through edits and redo walks forward again', () => {
  let h = emptyHistory<string>()
  let value = 'a'
  for (const next of ['b', 'c']) {
    h = record(h, value)
    value = next
  }
  const u1 = undo(h, value)!
  assert.equal(u1.value, 'b')
  const u2 = undo(u1.history, u1.value)!
  assert.equal(u2.value, 'a')
  assert.equal(undo(u2.history, u2.value), null, 'nothing left to undo')
  const r1 = redo(u2.history, u2.value)!
  assert.equal(r1.value, 'b')
  assert.equal(redo(r1.history, r1.value)!.value, 'c')
})

test('a new edit clears what could be redone; the history is capped', () => {
  let h = record(emptyHistory<number>(), 1)
  const u = undo(h, 2)!
  h = record(u.history, u.value)
  assert.equal(redo(h, 3), null)
  let capped = emptyHistory<number>()
  for (let i = 0; i < 150; i++) capped = record(capped, i, 100)
  assert.equal(capped.past.length, 100)
  assert.equal(capped.past[0], 50)
})
