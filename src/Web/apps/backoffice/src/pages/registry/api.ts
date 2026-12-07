import { fetchAll, fetchList, type ListQuery } from '@/shared'
import { apiJson, type L } from '@/shared'

/* Registry module (entity types, entities, representatives, records). DTOs: src/Services/Registry/Dsp.Registry.Application/Dtos.cs. */

export type EntityStatus = 'PendingVerification' | 'Active' | 'Suspended' | 'Closed'
export type RegistryItemStatus = 'Active' | 'Suspended' | 'Expired' | 'Revoked' | 'Cancelled'
export type RegistryItemAction = 'Issued' | 'Renewed' | 'Amended' | 'Suspended' | 'Resumed' | 'Revoked' | 'Cancelled' | 'Expired'
/** Flags enum serialised by name: "Person", "Entity" or "Any" (both). */
export type HolderKinds = 'Person' | 'Entity' | 'Any'
export type HolderKind = 'Person' | 'Entity'

export const ENTITY_STATUSES: EntityStatus[] = ['PendingVerification', 'Active', 'Suspended', 'Closed']
export const ITEM_STATUSES: RegistryItemStatus[] = ['Active', 'Suspended', 'Expired', 'Revoked', 'Cancelled']
export const HOLDER_KINDS: HolderKinds[] = ['Entity', 'Person', 'Any']

export interface Paged<T> {
  items: T[]
  page: number
  pageSize: number
  totalCount: number
}

/** An identifying field of an entity type; together the fields are unique within the type. */
export interface EntityIdentifier {
  key: string
  label: L
  pattern?: string | null
  upperCase: boolean
}

export interface EntityRole {
  code: string
  name: L
  isOwner: boolean
  canManageOthers: boolean
  /** A registrant may choose this role when registering an entity (the owner role always can). */
  canSelfRegister?: boolean
  /** Longest authorisation in months (authorisation letter validity); null = no end required. */
  maxAuthorizationMonths?: number | null
}

export interface EntityType {
  code: string
  name: L
  description?: L | null
  identifiers: EntityIdentifier[]
  profileSchema: Record<string, unknown>
  profileUiSchema: Record<string, unknown>
  requiresVerification: boolean
  roles: EntityRole[]
  isActive: boolean
  /** Hidden catalogue service citizens register this type through (reviewed by its workflow); null = direct registration. */
  registrationServiceCode?: string | null
  /** Connector that looks entities of this type up in an external system (pre-fills the citizen's form); null = none. */
  lookupConnectorCode?: string | null
}

/**
 * A lookup in an external system (e.g. the licensing system), configured in the back office. Header values like
 * "{secret:Some:Config:Key}" are read from configuration on the server (secrets are never stored here).
 */
export interface LookupConnector {
  code: string
  name: L
  /** e.g. https://licensing.example.ae/api/licences/{issuingAuthority}/{tradeLicenseNumber} */
  urlTemplate: string
  headers: Record<string, string>
  timeoutSeconds: number
  /** Response paths for the entity's name per language, e.g. { en: "nameEn", ar: "nameAr" }. */
  namePaths: Record<string, string>
  /** Profile field → dot path in the response. */
  profileMapping: Record<string, string>
  isActive: boolean
}

export type LookupConnectorInput = Omit<LookupConnector, 'code'>

export type EntityTypeInput = Omit<EntityType, 'code'>

export interface Representative {
  id: string
  userId?: string | null
  emiratesId?: string | null
  name: L
  roleCode: string
  roleName: L
  isMain: boolean
  canManageOthers: boolean
  /** Service categories (catalogue topic slugs); empty = all categories. */
  allowedCategories: string[]
  validUntil?: string | null
  frozenFrom?: string | null
  frozenUntil?: string | null
  isActive: boolean
  addedAt: string
}

export interface EntitySummary {
  id: string
  typeCode: string
  typeName: L
  name: L
  identifiers: Record<string, string>
  status: EntityStatus
  version: number
  updatedAt: string
}

export interface RegistryEntity {
  id: string
  typeCode: string
  typeName: L
  name: L
  identifiers: Record<string, string>
  profile: Record<string, unknown>
  verificationReference?: string | null
  status: EntityStatus
  version: number
  representatives: Representative[]
  createdAt: string
  updatedAt: string
  updatedBy: string
}

export interface ItemHolder {
  kind: HolderKind
  id: string
  name: L
  entityVersion?: number | null
  entityTypeCode?: string | null
}

export interface RegistryItemType {
  code: string
  name: L
  description?: L | null
  numberPrefix: string
  validityMonths?: number | null
  holders: HolderKinds
  /** Entity types whose entities may hold the record (empty = any entity type). */
  holderEntityTypes?: string[]
  isActive: boolean
  parentTypeCode?: string | null
  /** Longest term one issue or renewal may grant; empty = the default validity. */
  maxTermMonths?: number | null
  /** Days before expiry to remind the holder on, e.g. [60, 30, 7]. */
  reminderDays?: number[]
  /** Reminder texts; placeholders {type}, {number}, {expiresOn}. Empty = the server stores its default texts. */
  reminderTitle?: L | null
  reminderBody?: L | null
  /** Certificate layout issued with every issue, renewal and amendment; null = none. */
  certificateTemplateCode?: string | null
}

export interface RegistryItemTypeInput {
  name: L
  description?: L | null
  numberPrefix: string
  validityMonths?: number | null
  holders: HolderKinds
  /** Entity types whose entities may hold the record (empty = any entity type). */
  holderEntityTypes?: string[]
  isActive: boolean
  parentTypeCode?: string | null
  /** Longest term one issue or renewal may grant; empty = the default validity. */
  maxTermMonths?: number | null
  /** Days before expiry to remind the holder on, e.g. [60, 30, 7]. */
  reminderDays?: number[]
  /** Reminder texts; placeholders {type}, {number}, {expiresOn}. Empty = the server stores its default texts. */
  reminderTitle?: L | null
  reminderBody?: L | null
  certificateTemplateCode?: string | null
}

export interface RegistryItemSummary {
  id: string
  typeCode: string
  typeName: L
  number: string
  holder: ItemHolder
  status: RegistryItemStatus
  issuedAt: string
  expiresAt?: string | null
  parentItemId?: string | null
}

export interface RegistryItemEvent {
  action: RegistryItemAction
  status: RegistryItemStatus
  expiresAt?: string | null
  at: string
  by: string
  applicationId?: string | null
  note?: string | null
}

export interface RegistryItem extends Omit<RegistryItemSummary, 'parentItemId'> {
  data: Record<string, unknown>
  sourceApplicationId?: string | null
  history: RegistryItemEvent[]
  parentItemId?: string | null
  /** Code the holder shares so others can check the record on the portal's verify page. */
  verificationCode?: string | null
  children: RegistryItemSummary[]
}

const enc = encodeURIComponent
const base = '/registry/admin'

export const registryAdminApi = {
  /** Up to 100 entity types (the Entity types page lists with fetchList; pickers search the server). */
  entityTypes: (signal?: AbortSignal) => fetchAll<EntityType>(`${base}/entity-types`, signal, { sort: ['code'] }),
  entityTypesPage: (query: ListQuery, signal?: AbortSignal) => fetchList<EntityType>(`${base}/entity-types`, query, signal),
  saveEntityType: (code: string, input: EntityTypeInput) => apiJson<EntityType>(`${base}/entity-types/${enc(code)}`, { method: 'PUT', body: input }),

  /** Server-side list: sort updatedAt, createdAt, identityKey, type, status; filters type, status, createdAt range. */
  entities: (query: ListQuery, signal?: AbortSignal) => fetchList<EntitySummary>(`${base}/entities`, query, signal),
  entity: (id: string, signal?: AbortSignal) => apiJson<RegistryEntity>(`${base}/entities/${enc(id)}`, { signal }),
  verify: (id: string, reference: string | null) => apiJson<RegistryEntity>(`${base}/entities/${enc(id)}/verify`, { method: 'POST', body: { reference } }),
  entityAction: (id: string, action: 'suspend' | 'reactivate' | 'close') => apiJson<RegistryEntity>(`${base}/entities/${enc(id)}/${action}`, { method: 'POST' }),

  /** Server-side list: sort issuedAt, expiresAt, number, status, type; filters type, status, holderId, issuedAt/expiresAt ranges. */
  items: (query: ListQuery, signal?: AbortSignal) => fetchList<RegistryItemSummary>(`${base}/items`, query, signal),
  item: (id: string, signal?: AbortSignal) => apiJson<RegistryItem>(`${base}/items/${enc(id)}`, { signal }),
  changeItemStatus: (id: string, status: RegistryItemStatus, note: string | null) =>
    apiJson<RegistryItem>(`${base}/items/${enc(id)}/status`, { method: 'POST', body: { status, note } }),

  connectors: (signal?: AbortSignal) => fetchAll<LookupConnector>(`${base}/connectors`, signal, { sort: ['code'] }),
  connectorsPage: (query: ListQuery, signal?: AbortSignal) => fetchList<LookupConnector>(`${base}/connectors`, query, signal),
  saveConnector: (code: string, input: LookupConnectorInput) => apiJson<LookupConnector>(`${base}/connectors/${enc(code)}`, { method: 'PUT', body: input }),

  itemTypes: (signal?: AbortSignal) => fetchAll<RegistryItemType>(`${base}/item-types`, signal, { sort: ['code'] }),
  itemTypesPage: (query: ListQuery, signal?: AbortSignal) => fetchList<RegistryItemType>(`${base}/item-types`, query, signal),
  saveItemType: (code: string, input: RegistryItemTypeInput) => apiJson<RegistryItemType>(`${base}/item-types/${enc(code)}`, { method: 'PUT', body: input }),
}
