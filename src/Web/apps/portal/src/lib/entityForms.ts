import { profileFieldTitle as schemaFieldTitle, profileProperties, profileValueText, type EntityType, type EntityLookupResult, type RegistryEntity } from '@dsp/shared'
import type { RJSFSchema, UiSchema } from '@dsp/ui'

/** Form data of the dynamic entity form: identifiers by key, names, and the profile as defined by the entity type. */
export interface EntityFormData {
  identifiers?: Record<string, string>
  nameEn?: string
  nameAr?: string
  profile?: Record<string, unknown>
}

type Translate = (key: string) => string

/**
 * The form for an entity type, built from its definition (identifier fields, profile JSON Schema and UI schema), so new
 * kinds of entity need no front-end change. Identifiers are only asked for when registering (they cannot change later).
 */
export function entityForm(type: EntityType, t: Translate, mode: 'register' | 'profile'): { schema: RJSFSchema; uiSchema: UiSchema } {
  const identifierProps: Record<string, RJSFSchema> = {}
  const identifierUi: UiSchema = { 'ui:title': t('entitiesX.identifiers') }
  for (const field of type.identifiers) {
    identifierProps[field.key] = { type: 'string', minLength: 1, maxLength: 100, ...(field.pattern ? { pattern: field.pattern } : {}) }
    identifierUi[field.key] = { 'ui:title': field.label }
  }

  const properties: Record<string, RJSFSchema> = {
    ...(mode === 'register'
      ? { identifiers: { type: 'object', required: type.identifiers.map((f) => f.key), properties: identifierProps } satisfies RJSFSchema }
      : {}),
    nameEn: { type: 'string', minLength: 2, maxLength: 200 },
    nameAr: { type: 'string', minLength: 2, maxLength: 200 },
  }
  const hasProfile = Object.keys(profileProperties(type.profileSchema)).length > 0
  if (hasProfile) properties.profile = type.profileSchema as RJSFSchema

  return {
    schema: { type: 'object', required: [...(mode === 'register' ? ['identifiers'] : []), 'nameEn', 'nameAr'], properties },
    uiSchema: {
      ...(mode === 'register' ? { identifiers: identifierUi } : {}),
      nameEn: { 'ui:title': t('registryX.nameEn') },
      nameAr: { 'ui:title': t('registryX.nameAr') },
      ...(hasProfile ? { profile: { 'ui:title': t('entitiesX.profile'), ...(type.profileUiSchema as UiSchema) } } : {}),
    },
  }
}

export function entityFormData(entity: RegistryEntity): EntityFormData {
  return { nameEn: entity.name.en, nameAr: entity.name.ar, profile: entity.profile }
}

/** Title of a profile field from the type's schema (also fields of conditional branches), if any. */
export function profileFieldTitle(type: EntityType | undefined, key: string, lang: string): string | undefined {
  return type ? schemaFieldTitle(type.profileSchema, key, lang) : undefined
}

/** A readable profile value: choice titles instead of codes, yes/no for booleans, lists joined. */
export function profileValue(type: EntityType | undefined, key: string, value: unknown, lang: string, yesNo: { yes: string; no: string }): string {
  return profileValueText(type?.profileSchema, key, value, lang, yesNo)
}

/**
 * Merges a lookup result into the form: the looked-up name and profile fill the form, while anything the user already
 * typed and the lookup did not provide is kept (they can still edit everything).
 */
export function mergeLookup<T extends EntityFormData>(data: T, result: EntityLookupResult): T {
  if (!result.found) return data
  return {
    ...data,
    nameEn: result.name?.en ?? data.nameEn,
    nameAr: result.name?.ar ?? data.nameAr,
    profile: { ...(data.profile ?? {}), ...(result.profile ?? {}) },
  }
}
