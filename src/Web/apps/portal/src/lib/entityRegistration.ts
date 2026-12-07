import { ApiError, type EntityRegistrationData, type EntityRole, type EntityType, type L, type Topic, type useLocale } from '@dsp/shared'
import type { RJSFSchema, UiSchema } from '@dsp/ui'
import { entityForm } from './entityForms'
import { bilingual } from './registryFormat'

/** Form data of the registration form: the entity form plus the registrant's role, authorisation end and terms. */
export interface RegistrationFormData {
  identifiers?: Record<string, string>
  nameEn?: string
  nameAr?: string
  profile?: Record<string, unknown>
  roleCode?: string
  validUntil?: string
  /** Service categories (topic slugs) the registrant may apply in; empty = all. */
  allowedCategories?: string[]
  termsAccepted?: boolean
}

type Translate = ReturnType<typeof useLocale>['t']
type Localize = (text: L | null | undefined) => string

/** Roles a registrant may choose (the owner role always can). */
export const selfRegistrableRoles = (type: EntityType): EntityRole[] => type.roles.filter((r) => r.isOwner || r.canSelfRegister)

/** Latest allowed authorisation end (yyyy-mm-dd) for a role, or undefined when the role needs none. */
export function maxAuthorizationDate(role: EntityRole | undefined, today = new Date()): string | undefined {
  if (!role?.maxAuthorizationMonths) return undefined
  const d = new Date(today)
  d.setMonth(d.getMonth() + role.maxAuthorizationMonths)
  return d.toISOString().slice(0, 10)
}

/**
 * The registration form for an entity type: identifiers, names and profile (from the type), the registrant's role (limited
 * to self-registrable roles), the authorisation end date and the terms. Built from data, so new entity types need no code.
 */
export function registrationForm(type: EntityType, t: Translate, l: Localize, termsText?: string, categories: Topic[] = []): { schema: RJSFSchema; uiSchema: UiSchema } {
  const base = entityForm(type, (key: string) => t(key), 'register')
  const roles = selfRegistrableRoles(type)
  const properties = { ...(base.schema.properties as Record<string, RJSFSchema>) }
  properties.roleCode = { type: 'string', oneOf: roles.map((r) => ({ const: r.code, title: l(r.name) })), default: roles.find((r) => r.isOwner)?.code ?? roles[0]?.code }
  properties.validUntil = { type: 'string', format: 'date' }
  if (categories.length > 0) {
    properties.allowedCategories = {
      type: 'array',
      uniqueItems: true,
      items: { type: 'string', oneOf: categories.map((c) => ({ const: c.slug, title: l(c.name) })) },
    }
  }
  properties.termsAccepted = { type: 'boolean' }
  return {
    schema: { ...base.schema, required: [...((base.schema.required as string[]) ?? []), 'roleCode', 'termsAccepted'], properties },
    uiSchema: {
      ...base.uiSchema,
      roleCode: { 'ui:title': t('entityRegX.role'), 'ui:description': t('entityRegX.roleHint') },
      validUntil: { 'ui:title': t('entityRegX.validUntil'), 'ui:description': t('entityRegX.validUntilHint') },
      allowedCategories: { 'ui:title': t('entityCatX.registrantCategories'), 'ui:description': t('entityCatX.registrantCategoriesHint'), 'ui:widget': 'checkboxes' },
      termsAccepted: { 'ui:title': t('entityRegX.terms'), ...(termsText ? { 'ui:description': termsText } : {}) },
      'ui:order': ['identifiers', 'nameEn', 'nameAr', 'profile', 'roleCode', 'validUntil', 'allowedCategories', 'termsAccepted', '*'],
    },
  }
}

/** Client-side checks the schema cannot express: the chosen role's authorisation limit and the terms. */
export function registrationProblems(type: EntityType, d: RegistrationFormData, t: Translate): Record<string, string[]> {
  const errors: Record<string, string[]> = {}
  const role = type.roles.find((r) => r.code === d.roleCode)
  const max = maxAuthorizationDate(role)
  if (max) {
    if (!d.validUntil) errors.validUntil = [t('entityRegX.validUntilRequired', { months: role!.maxAuthorizationMonths })]
    else if (d.validUntil > max) errors.validUntil = [t('entityRegX.validUntilTooLate', { months: role!.maxAuthorizationMonths })]
  }
  if (d.validUntil && d.validUntil <= new Date().toISOString().slice(0, 10)) errors.validUntil = [t('entityRegX.validUntilPast')]
  if (!d.termsAccepted) errors.termsAccepted = [t('entityRegX.termsRequired')]
  return errors
}

/** Application data (the registration convention) from the form. */
export function toRegistrationData(type: EntityType, d: RegistrationFormData): EntityRegistrationData {
  return {
    entity: { typeCode: type.code, identifiers: d.identifiers ?? {}, name: bilingual(d.nameEn, d.nameAr), profile: d.profile ?? {} },
    representative: { roleCode: d.roleCode ?? '', validUntil: d.validUntil ? `${d.validUntil}T23:59:59Z` : null, allowedCategories: d.allowedCategories ?? [] },
    termsAccepted: !!d.termsAccepted,
  }
}

/** The form from earlier application data (for corrections). */
export function fromRegistrationData(data: EntityRegistrationData): RegistrationFormData {
  return {
    identifiers: data.entity.identifiers,
    nameEn: data.entity.name?.en,
    nameAr: data.entity.name?.ar,
    profile: data.entity.profile,
    roleCode: data.representative?.roleCode,
    validUntil: data.representative?.validUntil ? data.representative.validUntil.slice(0, 10) : undefined,
    allowedCategories: data.representative?.allowedCategories ?? (data.representative as { allowedServices?: string[] } | undefined)?.allowedServices ?? [],
    termsAccepted: data.termsAccepted,
  }
}

/** Server errors use the data convention's paths; map them onto the form's fields. */
export function mapRegistrationError(error: unknown): unknown {
  if (!(error instanceof ApiError) || !error.problem.errors) return error
  const errors: Record<string, string[]> = {}
  for (const [key, messages] of Object.entries(error.problem.errors)) {
    const path = key.replace(/^\//, '').replace(/\./g, '/')
    const mapped = path === 'representative/roleCode' ? 'roleCode'
      : path === 'representative/validUntil' ? 'validUntil'
      : path === 'representative/allowedCategories' ? 'allowedCategories'
      : path === 'entity/name' ? 'nameEn'
      : path.replace(/^entity\//, '')
    errors[mapped] = [...(errors[mapped] ?? []), ...messages]
  }
  return new ApiError(error.status, { ...error.problem, errors })
}

/** The registration form's fields per part of the stored application data (entity, representative, termsAccepted). */
const FIELDS_BY_PART: Record<string, string[]> = {
  entity: ['identifiers', 'nameEn', 'nameAr', 'profile'],
  representative: ['roleCode', 'validUntil', 'allowedCategories'],
  termsAccepted: ['termsAccepted'],
}

/** For a correction limited to some parts: the form fields to show read-only (none when the whole form may change). */
export function lockedRegistrationFields(parts: string[] | undefined): string[] {
  if (!parts?.length) return []
  return Object.entries(FIELDS_BY_PART)
    .filter(([part]) => !parts.includes(part))
    .flatMap(([, fields]) => fields)
}
