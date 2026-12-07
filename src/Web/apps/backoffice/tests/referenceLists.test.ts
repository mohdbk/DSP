// Reference-list fields ("x-dsp-list"): the form renderer resolves them into labelled choices from back-office lists,
// and the read-only display helpers then show labels instead of codes.
import assert from 'node:assert/strict'
import { test } from 'node:test'
import validator from '@rjsf/validator-ajv8'
import { listCodesIn, resolveListRefs } from '../../../packages/ui/src/schema-form/referenceLists.ts'
import { profileValueText } from '../../../packages/shared/src/lib/profileSchema.ts'

const schema = {
  type: 'object',
  properties: {
    legalForm: { type: 'string', title: 'Legal form', 'x-dsp-list': 'legal-forms' },
    emirates: { type: 'array', uniqueItems: true, items: { type: 'string', 'x-dsp-list': 'emirates' } },
    other: { type: 'string', 'x-dsp-list': 'not-loaded' },
  },
  if: { properties: { legalForm: { const: 'llc' } } },
  then: { properties: { sector: { type: 'string', 'x-dsp-list': 'sectors' } } },
}

const lists = {
  'legal-forms': { code: 'legal-forms', items: [{ code: 'llc', labels: { en: 'Limited liability company', ar: 'شركة ذات مسؤولية محدودة' } }, { code: 'partnership', labels: { en: 'Partnership' } }] },
  emirates: { code: 'emirates', items: [{ code: 'dubai', labels: { en: 'Dubai', ar: 'دبي' } }] },
  sectors: { code: 'sectors', items: [{ code: 'private', labels: { en: 'Private', ar: 'خاص' } }] },
}

test('finds every list a schema references, including conditional branches and array items', () => {
  assert.deepEqual(listCodesIn(schema).sort(), ['emirates', 'legal-forms', 'not-loaded', 'sectors'])
})

test('resolves list fields into labelled choices in the requested language, falling back to English', () => {
  const ar = resolveListRefs(schema, lists, 'ar') as typeof schema & Record<string, any>
  assert.deepEqual(ar.properties.legalForm.oneOf, [
    { const: 'llc', title: 'شركة ذات مسؤولية محدودة' },
    { const: 'partnership', title: 'Partnership' },
  ])
  assert.deepEqual(ar.properties.emirates.items.oneOf, [{ const: 'dubai', title: 'دبي' }])
  assert.deepEqual(ar.then.properties.sector.oneOf, [{ const: 'private', title: 'خاص' }])
  assert.equal(ar.properties.other.oneOf, undefined) // a list that is not loaded is left as is
  assert.equal((schema.properties.legalForm as Record<string, unknown>).oneOf, undefined) // the input is not modified
})

test('the resolved schema validates only list codes, and displays show labels', () => {
  const resolved = resolveListRefs(schema, lists, 'en')
  assert.equal(validator.isValid(resolved as never, { legalForm: 'llc' }, resolved as never), true)
  assert.equal(validator.isValid(resolved as never, { legalForm: 'Local Company' }, resolved as never), false)
  const yesNo = { yes: 'Yes', no: 'No' }
  assert.equal(profileValueText(resolved, 'legalForm', 'llc', 'en', yesNo), 'Limited liability company')
  assert.equal(profileValueText(resolved, 'emirates', ['dubai'], 'en', yesNo), 'Dubai')
  assert.equal(profileValueText(resolved, 'sector', 'private', 'en', yesNo), 'Private')
})
