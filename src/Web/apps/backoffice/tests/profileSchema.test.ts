// Entity profile schemas with conditional fields (if/then/else) and labelled choices (oneOf const/title):
// the display helpers find fields in every branch, and RJSF (the form renderer) shows only the branch that applies.
import assert from 'node:assert/strict'
import { test } from 'node:test'
import { retrieveSchema } from '@rjsf/utils'
import validator from '@rjsf/validator-ajv8'
import { profileFieldTitle, profileProperties, profileValueText } from '../../../packages/shared/src/lib/profileSchema.ts'

// The seeded Organisation profile (RegistrySeeder.CreateOrganizationType), trimmed to what is tested.
const organisation = {
  type: 'object',
  required: ['legalForm', 'established'],
  properties: {
    legalForm: { type: 'string', title: 'Legal form', oneOf: [{ const: 'llc', title: 'Limited liability company' }, { const: 'partnership', title: 'Partnership' }] },
    established: { type: 'boolean', title: 'Already established' },
    activities: { type: 'array', title: 'Activities', items: { type: 'string' } },
  },
  if: { properties: { established: { const: true } }, required: ['established'] },
  then: { properties: { licenceIssueDate: { type: 'string', format: 'date', title: 'Licence issue date' } }, required: ['licenceIssueDate'] },
  else: { properties: { initialApprovalNumber: { type: 'string', title: 'Initial approval number' } }, required: ['initialApprovalNumber'] },
} as const

const yesNo = { yes: 'Yes', no: 'No' }

test('fields of conditional branches are known, with their titles', () => {
  assert.deepEqual(Object.keys(profileProperties(organisation)).sort(), ['activities', 'established', 'initialApprovalNumber', 'legalForm', 'licenceIssueDate'])
  assert.equal(profileFieldTitle(organisation, 'licenceIssueDate', 'en'), 'Licence issue date')
  assert.equal(profileFieldTitle(organisation, 'initialApprovalNumber', 'en'), 'Initial approval number')
  assert.equal(profileFieldTitle(organisation, 'unknown', 'en'), undefined)
  assert.equal(profileFieldTitle({ properties: { x: { title: { en: 'Name', ar: 'الاسم' } } } }, 'x', 'ar'), 'الاسم')
})

test('values are shown with choice titles, yes/no and joined lists', () => {
  assert.equal(profileValueText(organisation, 'legalForm', 'llc', 'en', yesNo), 'Limited liability company')
  assert.equal(profileValueText(organisation, 'legalForm', 'other', 'en', yesNo), 'other')
  assert.equal(profileValueText(organisation, 'established', false, 'en', yesNo), 'No')
  assert.equal(profileValueText(organisation, 'activities', ['4610', '4690'], 'en', yesNo), '4610, 4690')
})

test('the form shows only the branch that applies, and requires its field', () => {
  const established = retrieveSchema(validator, organisation as never, organisation as never, { established: true })
  assert.ok('licenceIssueDate' in (established.properties ?? {}))
  assert.ok(!('initialApprovalNumber' in (established.properties ?? {})))
  assert.ok((established.required ?? []).includes('licenceIssueDate'))

  const notYet = retrieveSchema(validator, organisation as never, organisation as never, { established: false })
  assert.ok('initialApprovalNumber' in (notYet.properties ?? {}))
  assert.ok(!('licenceIssueDate' in (notYet.properties ?? {})))

  const missing = validator.validateFormData({ legalForm: 'llc', established: false }, organisation as never)
  assert.ok(missing.errors.some((e) => e.params && (e.params as { missingProperty?: string }).missingProperty === 'initialApprovalNumber'))
  assert.equal(validator.validateFormData({ legalForm: 'llc', established: true, licenceIssueDate: '2021-03-14' }, organisation as never).errors.length, 0)
})
