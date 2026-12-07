// Form builder: JSON Schema + UI schema ⇄ builder model, round-tripping real service forms.
import assert from 'node:assert/strict'
import { readFileSync } from 'node:fs'
import { test } from 'node:test'
import { fromSchema, keyFrom, toSchema, type BuilderModel } from '../src/pages/catalog/editor/formModel.ts'

const fixture = JSON.parse(readFileSync(new URL('../../../../../scripts/fixtures/smoke-test-service.json', import.meta.url), 'utf-8'))
const form = fixture.application.form

test('a real service form round-trips unchanged', () => {
  const model = fromSchema(form.schema, form.uiSchema)
  assert.ok(model, 'the builder understands the form')
  const back = toSchema(model!)
  assert.deepEqual(back.schema, form.schema)
  assert.deepEqual(back.uiSchema, form.uiSchema)
  assert.deepEqual(Object.keys(back.schema.properties as object), Object.keys(form.schema.properties), 'field order is kept')
})

test('sections, types, required and fixed choices are read', () => {
  const model = fromSchema(form.schema, form.uiSchema)!
  const student = model.sections.find((s) => s.key === 'student')!
  assert.equal(student.required, true)
  assert.deepEqual(student.fields.map((f) => [f.key, f.type, f.required]), [
    ['fullName', 'text', true],
    ['dateOfBirth', 'date', true],
    ['emiratesId', 'emiratesId', false],
  ])
  const grade = model.sections.find((s) => s.key === 'certificate')!.fields.find((f) => f.key === 'grade')!
  assert.equal(grade.type, 'choice')
  assert.deepEqual(grade.options?.[2], { value: '12', label: { en: 'Grade 12', ar: 'الصف الثاني عشر' } })
  const notes = model.sections.at(-1)!
  assert.equal(notes.key, '', 'top-level fields keep their place, in an unnamed section')
  assert.equal(notes.fields[0].type, 'longText')
})

test('a built form produces the AEGOV patterns and reference lists', () => {
  const model: BuilderModel = {
    sections: [
      {
        key: 'applicant',
        title: { en: 'Applicant', ar: 'مقدم الطلب' },
        required: true,
        fields: [
          { key: 'mobile', type: 'phone', label: { en: 'Mobile', ar: 'الجوال' }, required: true },
          { key: 'legalForm', type: 'choice', list: 'legal-forms', label: { en: 'Legal form', ar: 'الشكل القانوني' }, required: false, help: { en: 'As on the licence', ar: 'كما في الرخصة' } },
          { key: 'agree', type: 'yesNo', label: { en: 'I agree', ar: 'أوافق' }, required: true },
        ],
      },
    ],
  }
  const { schema, uiSchema } = toSchema(model)
  const applicant = (schema.properties as Record<string, Record<string, unknown>>).applicant
  assert.deepEqual(applicant.required, ['mobile', 'agree'])
  assert.deepEqual((applicant.properties as Record<string, unknown>).mobile, { type: 'string', format: 'tel' })
  assert.deepEqual((applicant.properties as Record<string, unknown>).legalForm, { type: 'string', 'x-dsp-list': 'legal-forms' })
  assert.equal((uiSchema.applicant as Record<string, Record<string, unknown>>).mobile['ui:widget'], undefined, 'the portal infers the contact-number widget from format tel')
  assert.deepEqual((uiSchema.applicant as Record<string, Record<string, unknown>>).legalForm['ui:help'], { en: 'As on the licence', ar: 'كما في الرخصة' })
  assert.deepEqual(fromSchema(schema, uiSchema), model)
})

test('forms the builder cannot show are left to the JSON editor', () => {
  assert.equal(fromSchema({ type: 'object', properties: { list: { type: 'array', items: { type: 'string' } } } }, {}), null)
  assert.equal(fromSchema({ type: 'object', properties: { a: { type: 'string' } }, if: {}, then: {} }, {}), null)
  assert.equal(fromSchema({ type: 'object', properties: { s: { type: 'object', properties: { deep: { type: 'object', properties: {} } } } } }, {}), null)
})

test('field keys come from the English label and stay unique', () => {
  assert.equal(keyFrom('Date of birth', []), 'dateOfBirth')
  assert.equal(keyFrom('Date of birth', ['dateOfBirth']), 'dateOfBirth2')
  assert.equal(keyFrom('', []), 'field')
  assert.equal(keyFrom('2nd address', []), 'f2ndAddress')
})
