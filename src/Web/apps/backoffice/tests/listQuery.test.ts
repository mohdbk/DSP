// Server-side lists: the URL ⇄ query mapping and the page-reset rules behind useServerList.
import assert from 'node:assert/strict'
import { test } from 'node:test'
import {
  activeFilterCount,
  applyListPatch,
  fromSearchParams,
  listQuery,
  toListParams,
  toSearchParams,
  toggleSort,
} from '../../../packages/shared/src/lib/listQuery.ts'

const defaults = { sort: ['-createdAt'], pageSize: 20, filters: { status: ['Open'] }, facets: ['status'] }

test('an empty URL gives the defaults', () => {
  const q = fromSearchParams(new URLSearchParams(), defaults)
  assert.deepEqual(q, { q: '', sort: ['-createdAt'], page: 1, pageSize: 20, filters: { status: ['Open'] }, ranges: {}, facets: ['status'] })
})

test('URL parameters round-trip, repeated filters are OR values, ranges keep from/to', () => {
  const url = new URLSearchParams('q=DSP-2026&sort=-dueAt,referenceNumber&page=3&pageSize=50&f.status=Open&f.status=Claimed&f.queue=officer&f.createdAt.from=2026-01-01&tab=all')
  const q = fromSearchParams(url, defaults)
  assert.deepEqual(q.sort, ['-dueAt', 'referenceNumber'])
  assert.deepEqual(q.filters, { status: ['Open', 'Claimed'], queue: ['officer'] })
  assert.deepEqual(q.ranges, { createdAt: { from: '2026-01-01' } })
  assert.equal(q.page, 3)
  const back = toSearchParams(q, url, defaults)
  assert.equal(back.get('tab'), 'all', 'unrelated parameters are kept')
  assert.deepEqual(fromSearchParams(back, defaults), q)
})

test('only non-default values are written to the URL', () => {
  const url = toSearchParams(listQuery(defaults), new URLSearchParams(), defaults)
  assert.equal(url.toString(), '')
})

test('clearing every filter is remembered, so defaults do not come back', () => {
  const cleared = applyListPatch(listQuery(defaults), { filters: {} })
  const url = toSearchParams(cleared, new URLSearchParams(), defaults)
  assert.equal(url.has('f.none'), true)
  assert.deepEqual(fromSearchParams(url, defaults).filters, {})
})

test('prefixes keep two lists apart in one URL', () => {
  const url = new URLSearchParams('a.q=x&b.q=y&b.page=2')
  assert.equal(fromSearchParams(url, {}, 'a.').q, 'x')
  assert.equal(fromSearchParams(url, {}, 'b.').page, 2)
  const next = toSearchParams({ ...fromSearchParams(url, {}, 'a.'), q: 'z' }, url, {}, 'a.')
  assert.equal(next.get('b.q'), 'y')
  assert.equal(next.get('a.q'), 'z')
})

test('request parameters follow the server contract', () => {
  const q = { ...listQuery(defaults), q: ' trade ', filters: { status: ['Open', 'Claimed'] }, ranges: { dueAt: { to: '2026-12-31' } } }
  assert.deepEqual(toListParams(q), { page: 1, pageSize: 20, q: 'trade', sort: '-createdAt', 'f.status': ['Open', 'Claimed'], 'f.dueAt.to': '2026-12-31', facets: 'status' })
})

test('anything that changes the result set goes back to page 1; a page change does not', () => {
  const onPage4 = { ...listQuery(defaults), page: 4 }
  assert.equal(applyListPatch(onPage4, { q: 'x' }).page, 1)
  assert.equal(applyListPatch(onPage4, { sort: ['dueAt'] }).page, 1)
  assert.equal(applyListPatch(onPage4, { pageSize: 50 }).page, 1)
  assert.equal(applyListPatch(onPage4, { filters: { status: ['Claimed'] } }).page, 1)
  assert.equal(applyListPatch(onPage4, { ranges: { dueAt: { from: '2026-01-01' } } }).page, 1)
  assert.equal(applyListPatch(onPage4, { page: 5 }).page, 5)
  // Same values (e.g. a re-typed identical search) keep the page.
  assert.equal(applyListPatch(onPage4, { q: '' }).page, 4)
  assert.equal(applyListPatch(onPage4, { filters: { status: ['Open'] } }).page, 4)
})

test('empty filters and ranges are dropped; counts include ranges', () => {
  const q = applyListPatch(listQuery(), { filters: { a: [], b: ['1', '2'] }, ranges: { c: {}, d: { from: 'x' } } })
  assert.deepEqual(q.filters, { b: ['1', '2'] })
  assert.deepEqual(q.ranges, { d: { from: 'x' } })
  assert.equal(activeFilterCount(q), 3)
})

test('sorting cycles none → ascending → descending → none; shift keeps other fields', () => {
  assert.deepEqual(toggleSort([], 'dueAt'), ['dueAt'])
  assert.deepEqual(toggleSort(['dueAt'], 'dueAt'), ['-dueAt'])
  assert.deepEqual(toggleSort(['-dueAt'], 'dueAt'), [])
  assert.deepEqual(toggleSort(['-dueAt'], 'createdAt'), ['createdAt'])
  assert.deepEqual(toggleSort(['-dueAt'], 'createdAt', true), ['-dueAt', 'createdAt'])
  assert.deepEqual(toggleSort(['-dueAt', 'createdAt'], 'createdAt', true), ['-dueAt', '-createdAt'])
})
