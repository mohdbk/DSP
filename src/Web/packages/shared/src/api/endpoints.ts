import { configureReferenceLists, type ReferenceListData } from '@dsp/ui'
import { ApiError, apiFetch, apiJson } from './client'
import type {
  ReferenceListSummary,
  AuditEntry,
  AuditEntryDetail,
  AuditRetention,
  AuditRetentionRun,
  AccessMe,
  ActingAs,
  ApplicantContext,
  EntityInput,
  EntityLookupResult,
  EntityProfileInput,
  EntitySummary,
  EntityType,
  RegistryEntity,
  RegistryItem,
  RegistryItemSummary,
  RecordVerification,
  RepresentativeInput,
  TransferOwnershipInput,
  AdminCurrency, AdminLanguage,
  TranslationItem,
  TranslationQuery,
  TranslationStat,
  AdminService,
  AdminServiceSummary,
  WorkflowOption,
  Process,
  ProcessDefinition,
  ProcessDesignerMetadata,
  ProcessSummary,
  ProcessValidation,
  ProcessVersion,
  ApplicationDetail,
  ApplicationSummary,
  Assignment,
  AssignmentInput,
  StaffMember,
  StaffMemberInput,
  L,
  BackofficeApplicationDetail,
  BackofficeApplicationQuery,
  BackofficeApplicationSummary,
  CreateApplicationResponse,
  DashboardStats,
  DocumentInfo,
  HumanTask,
  BulkTaskAction,
  BulkTaskResult,
  QueueLeader,
  QueueSettings,
  RestConnector,
  RestConnectorInput,
  RestMethod,
  RestTestResult,
  Certificate,
  CertificateTemplate,
  CertificateTemplateInput,
  CertificateVerification,
  NotificationPage,
  PagedResult,
  Payment,
  Permission,
  PublishedService,
  Role,
  RoleInput,
  ServiceDocument,
  ServiceDocumentItem,
  ServiceSummary,
  ServiceVersion,
  TaskScope,
  TaskStatus,
  Topic,
  TopicInput,
} from './types'

const enc = encodeURIComponent

/* Catalog (public) */
/** Reference lists (legal forms, sectors, emirates…): public reads used by forms with "x-dsp-list" fields. */
export const referenceApi = {
  /** Every list (the endpoint is paged; this reads all pages). */
  lists: (signal?: AbortSignal) => fetchAll<ReferenceListSummary>('/reference/lists', signal, { sort: ['name'] }),
  list: (code: string, signal?: AbortSignal, parent?: string) =>
    apiJson<ReferenceListData>(`/reference/lists/${encodeURIComponent(code)}`, { auth: false, signal, query: { parent } }),
}

// Forms (SchemaForm in @dsp/ui) load reference lists through the app's configured API base.
configureReferenceLists((code, signal) => referenceApi.list(code, signal))

export const catalogApi = {
  topics: (signal?: AbortSignal) => apiJson<Topic[]>('/catalog/topics', { auth: false, signal }),
  services: (filter: { topic?: string; audience?: string; q?: string } = {}, signal?: AbortSignal) =>
    apiJson<ServiceSummary[]>('/catalog/services', { auth: false, signal, query: filter }),
  service: (idOrSlug: string, signal?: AbortSignal) => apiJson<PublishedService>(`/catalog/services/${enc(idOrSlug)}`, { auth: false, signal }),
}

/* Catalog (back office) */
export const catalogAdminApi = {
  /** First 100 services (pickers search the server instead; the catalogue page lists with fetchList). */
  list: (signal?: AbortSignal) => fetchAll<AdminServiceSummary>('/catalog/admin/services', signal, { sort: ['name'] }),
  get: (id: string, signal?: AbortSignal) => apiJson<AdminService>(`/catalog/admin/services/${enc(id)}`, { signal }),
  create: (document: ServiceDocument) => apiJson<AdminService>('/catalog/admin/services', { method: 'POST', body: { document } }),
  saveDraft: (id: string, document: ServiceDocument) => apiJson<AdminService>(`/catalog/admin/services/${enc(id)}/draft`, { method: 'PUT', body: { document } }),
  discardDraft: (id: string) => apiJson<void>(`/catalog/admin/services/${enc(id)}/draft`, { method: 'DELETE' }),
  publishDraft: (id: string) => apiJson<AdminService>(`/catalog/admin/services/${enc(id)}/draft/publish`, { method: 'POST' }),
  version: (id: string, version: number, signal?: AbortSignal) => apiJson<ServiceVersion>(`/catalog/admin/services/${enc(id)}/versions/${version}`, { signal }),
  activate: (id: string) => apiJson<void>(`/catalog/admin/services/${enc(id)}/activate`, { method: 'POST' }),
  deactivate: (id: string) => apiJson<void>(`/catalog/admin/services/${enc(id)}/deactivate`, { method: 'POST' }),
  topics: (signal?: AbortSignal) => fetchAll<Topic>('/catalog/admin/topics', signal, { sort: ['order'] }),
  /** Workflows a service may name: platform workflows first, then Service Studio processes (inactive ones flagged). */
  workflows: (signal?: AbortSignal) => fetchAll<WorkflowOption>('/catalog/admin/workflows', signal),
  createTopic: (topic: TopicInput) => apiJson<Topic>('/catalog/admin/topics', { method: 'POST', body: topic }),
  updateTopic: (slug: string, topic: TopicInput) => apiJson<Topic>(`/catalog/admin/topics/${enc(slug)}`, { method: 'PUT', body: topic }),
}

/* Applications (citizen) */
export const applicationsApi = {
  /** `organizationId`: apply on behalf of an entity (its id; the field keeps its original name); `registryItemId`: the record the application is about. */
  create: (serviceId: string, data: Record<string, unknown>, on?: { organizationId?: string; registryItemId?: string }) =>
    apiJson<CreateApplicationResponse>('/applications', {
      method: 'POST',
      body: { serviceId, data, organizationId: on?.organizationId || undefined, registryItemId: on?.registryItemId || undefined },
    }),
  mine: (signal?: AbortSignal) => apiJson<ApplicationSummary[]>('/applications/mine', { signal }),
  get: (id: string, signal?: AbortSignal) => apiJson<ApplicationDetail>(`/applications/${enc(id)}`, { signal }),
  resubmit: (id: string, data: Record<string, unknown>) => apiJson<void>(`/applications/${enc(id)}/data`, { method: 'PUT', body: { data } }),
  cancel: (id: string) => apiJson<void>(`/applications/${enc(id)}/cancel`, { method: 'POST' }),
}

/* Registry (citizen): entities they represent (organisations, establishments…), and records they or their entities hold */
export const registryApi = {
  // A unified list now (same fields as the admin entity types); callers still get the array.
  entityTypes: (signal?: AbortSignal) => fetchAll<EntityType>('/registry/me/entity-types', signal, { sort: ['code'] }),
  /** Looks an entity up in the external system its type is connected to (pre-fills the registration form). */
  lookup: (typeCode: string, identifiers: Record<string, string>) =>
    apiJson<EntityLookupResult>(`/registry/me/entity-types/${enc(typeCode)}/lookup`, { method: 'POST', body: { identifiers } }),
  entities: (signal?: AbortSignal) => apiJson<EntitySummary[]>('/registry/me/entities', { signal }),
  entity: (id: string, signal?: AbortSignal) => apiJson<RegistryEntity>(`/registry/me/entities/${enc(id)}`, { signal }),
  register: (body: EntityInput) => apiJson<RegistryEntity>('/registry/me/entities', { method: 'POST', body }),
  updateProfile: (id: string, body: EntityProfileInput) => apiJson<RegistryEntity>(`/registry/me/entities/${enc(id)}/profile`, { method: 'PUT', body }),
  addRepresentative: (id: string, body: RepresentativeInput) => apiJson<RegistryEntity>(`/registry/me/entities/${enc(id)}/representatives`, { method: 'POST', body }),
  transferOwnership: (id: string, body: TransferOwnershipInput) =>
    apiJson<RegistryEntity>(`/registry/me/entities/${enc(id)}/transfer-ownership`, { method: 'POST', body }),
  removeRepresentative: (id: string, representativeId: string) =>
    apiJson<RegistryEntity>(`/registry/me/entities/${enc(id)}/representatives/${enc(representativeId)}`, { method: 'DELETE' }),
  canAct: (id: string, service?: string, signal?: AbortSignal) => apiJson<ActingAs>(`/registry/me/entities/${enc(id)}/can-act`, { signal, query: { service } }),
  applicantContext: (q: { entityId?: string; service?: string; itemId?: string }, signal?: AbortSignal) =>
    apiJson<ApplicantContext>('/registry/me/applicant-context', { signal, query: q }),
  items: (signal?: AbortSignal) => apiJson<RegistryItemSummary[]>('/registry/me/items', { signal }),
  item: (id: string, signal?: AbortSignal) => apiJson<RegistryItem>(`/registry/me/items/${enc(id)}`, { signal }),
  /** Public: checks a record by the verification code its holder shared. */
  verify: (code: string, signal?: AbortSignal) => apiJson<RecordVerification>(`/registry/verify/${enc(code.trim().toUpperCase())}`, { signal, auth: false }),
}

/* Applications (back office) */
export const backofficeApi = {
  dashboard: (signal?: AbortSignal) => apiJson<DashboardStats>('/backoffice/dashboard', { signal }),
  applications: (q: BackofficeApplicationQuery, signal?: AbortSignal) => {
    const query: Record<string, string | number | undefined> = {
      status: q.status || undefined,
      serviceId: q.serviceId,
      q: q.q,
      page: q.page ?? 1,
      pageSize: q.pageSize ?? 20,
    }
    for (const [path, value] of Object.entries(q.fields ?? {})) if (path && value) query[`field.${path}`] = value
    return apiJson<PagedResult<BackofficeApplicationSummary>>('/backoffice/applications', { signal, query })
  },
  application: (id: string, signal?: AbortSignal) => apiJson<BackofficeApplicationDetail>(`/backoffice/applications/${enc(id)}`, { signal }),
}

/* Workflow task inbox */
export const tasksApi = {
  list: (q: { scope: TaskScope; status?: TaskStatus; applicationId?: string; page?: number; pageSize?: number; sla?: 'onTrack' | 'dueSoon' | 'overdue' }, signal?: AbortSignal) =>
    apiJson<PagedResult<HumanTask>>('/workflow/tasks', {
      signal,
      // List contract: scope is the base set; everything else is a filter (f.<field>).
      query: { scope: q.scope, 'f.status': q.status, 'f.applicationId': q.applicationId, 'f.sla': q.sla, page: q.page ?? 1, pageSize: q.pageSize ?? 20 },
    }),
  get: (id: string, signal?: AbortSignal) => apiJson<HumanTask>(`/workflow/tasks/${enc(id)}`, { signal }),
  claim: (id: string) => apiJson<void>(`/workflow/tasks/${enc(id)}/claim`, { method: 'POST' }),
  release: (id: string) => apiJson<void>(`/workflow/tasks/${enc(id)}/release`, { method: 'POST' }),
  complete: (id: string, outcome: string, note?: string, decision?: { reasons?: string[]; correctionFields?: string[] }) =>
    apiJson<void>(`/workflow/tasks/${enc(id)}/complete`, {
      method: 'POST',
      body: { outcome, note: note || undefined, reasons: decision?.reasons?.length ? decision.reasons : undefined, correctionFields: decision?.correctionFields?.length ? decision.correctionFields : undefined },
    }),
  /** `names` (per language, from the staff directory) wins over the single `userName`. */
  assign: (id: string, userId: string, userName: string, names?: L) => apiJson<void>(`/workflow/tasks/${enc(id)}/assign`, { method: 'POST', body: { userId, userName, names } }),
  /** Supervisors: assign or release up to 200 tasks; each task's result is reported. */
  bulk: (action: BulkTaskAction, ids: string[], userId?: string, userName?: string, names?: L) =>
    apiJson<BulkTaskResult[]>('/workflow/tasks/bulk', { method: 'POST', body: { action, ids, userId: userId || undefined, userName: userName || undefined, names } }),
}

/* Task queues and their team leaders */
export const queuesApi = {
  list: (signal?: AbortSignal) => fetchAll<QueueSettings>('/workflow/queues', signal, { sort: ['queue'] }),
  setLeaders: (queue: string, leaders: QueueLeader[]) => apiJson<QueueSettings>(`/workflow/queues/${enc(queue)}`, { method: 'PUT', body: { leaders } }),
}

/* Connections to external systems used by "rest" process steps */
export const connectorsApi = {
  list: (signal?: AbortSignal) => fetchAll<RestConnector>('/workflow/connectors', signal, { sort: ['code'] }),
  save: (code: string, input: RestConnectorInput) => apiJson<RestConnector>(`/workflow/connectors/${enc(code)}`, { method: 'PUT', body: input }),
  setActive: (code: string, active: boolean) => apiJson<RestConnector>(`/workflow/connectors/${enc(code)}/active`, { method: 'POST', body: { active } }),
  test: (code: string, method: RestMethod, path: string, body?: string | null) =>
    apiJson<RestTestResult>(`/workflow/connectors/${enc(code)}/test`, { method: 'POST', body: { method, path, body: body || null } }),
}

/** Fetches a file with the bearer token and saves it via a temporary blob URL. */
async function saveFile(path: string, fileName: string) {
  const res = await apiFetch(path)
  const url = URL.createObjectURL(await res.blob())
  const a = document.createElement('a')
  a.href = url
  a.download = fileName
  document.body.appendChild(a)
  a.click()
  a.remove()
  setTimeout(() => URL.revokeObjectURL(url), 10_000)
}

/* Certificates: layouts (back office), issued certificates, public verification */
export const certificatesApi = {
  templates: (signal?: AbortSignal) => fetchAll<CertificateTemplate>('/documents/admin/certificate-templates', signal, { sort: ['code'] }),
  saveTemplate: (code: string, input: CertificateTemplateInput) =>
    apiJson<CertificateTemplate>(`/documents/admin/certificate-templates/${enc(code)}`, { method: 'PUT', body: input }),
  setTemplateActive: (code: string, active: boolean) =>
    apiJson<CertificateTemplate>(`/documents/admin/certificate-templates/${enc(code)}/active`, { method: 'POST', body: { active } }),
  /** Renders an unsaved layout with sample data; returns the PDF. */
  preview: async (input: CertificateTemplateInput): Promise<Blob> =>
    (await apiFetch('/documents/admin/certificate-templates/preview', { method: 'POST', body: input })).blob(),
  search: (query: { applicationId?: string; itemId?: string; number?: string }, signal?: AbortSignal) =>
    fetchAll<Certificate>('/documents/admin/certificates', signal, {
      sort: ['-issuedAt'],
      filters: Object.fromEntries(Object.entries(query).filter(([, v]) => !!v).map(([k, v]) => [k, [v as string]])),
    }),
  revoke: (id: string, reason: string) => apiJson<Certificate>(`/documents/admin/certificates/${enc(id)}/revoke`, { method: 'POST', body: { reason } }),
  mine: (signal?: AbortSignal) => apiJson<Certificate[]>('/documents/certificates/mine', { signal }),
  download: (c: Pick<Certificate, 'id' | 'number'>) => saveFile(`/documents/certificates/${enc(c.id)}/pdf`, `${c.number}.pdf`),
  verify: (code: string, signal?: AbortSignal) =>
    apiJson<CertificateVerification>(`/documents/certificates/verify/${enc(code.trim().toUpperCase())}`, { signal, auth: false }),
}

/* Service Studio processes (docs/api-contract.md §3.2) */
export const processesApi = {
  list: (signal?: AbortSignal) => fetchAll<ProcessSummary>('/workflow/processes', signal, { sort: ['name'] }),
  metadata: (signal?: AbortSignal) => apiJson<ProcessDesignerMetadata>('/workflow/processes/designer-metadata', { signal }),
  validate: (definition: ProcessDefinition, signal?: AbortSignal) =>
    apiJson<ProcessValidation>('/workflow/processes/validate', { method: 'POST', body: { definition }, signal }),
  get: (id: string, signal?: AbortSignal) => apiJson<Process>(`/workflow/processes/${enc(id)}`, { signal }),
  create: (definition: ProcessDefinition) => apiJson<Process>('/workflow/processes', { method: 'POST', body: { definition } }),
  saveDraft: (id: string, definition: ProcessDefinition) => apiJson<Process>(`/workflow/processes/${enc(id)}/draft`, { method: 'PUT', body: { definition } }),
  discardDraft: (id: string) => apiJson<Process>(`/workflow/processes/${enc(id)}/draft`, { method: 'DELETE' }),
  publish: (id: string) => apiJson<Process>(`/workflow/processes/${enc(id)}/draft/publish`, { method: 'POST' }),
  activate: (id: string) => apiJson<Process>(`/workflow/processes/${enc(id)}/activate`, { method: 'POST' }),
  deactivate: (id: string) => apiJson<Process>(`/workflow/processes/${enc(id)}/deactivate`, { method: 'POST' }),
  version: (id: string, version: number, signal?: AbortSignal) => apiJson<ProcessVersion>(`/workflow/processes/${enc(id)}/versions/${version}`, { signal }),
  /** Copies an earlier version into the draft (history is kept). */
  restoreVersion: (id: string, version: number) => apiJson<Process>(`/workflow/processes/${enc(id)}/versions/${version}/restore`, { method: 'POST' }),
}

/* Payments */
export const paymentsApi = {
  /** null when no payment exists (yet). */
  byApplication: async (applicationId: string, signal?: AbortSignal): Promise<Payment | null> => {
    try {
      return await apiJson<Payment>(`/payments/by-application/${enc(applicationId)}`, { signal })
    } catch (err) {
      if (err instanceof ApiError && err.status === 404) return null
      throw err
    }
  },
  pay: (paymentId: string) => apiJson<Payment>(`/payments/${enc(paymentId)}/pay`, { method: 'POST' }),
}

/* Documents */
export const documentsApi = {
  upload: (applicationId: string, document: Pick<ServiceDocumentItem, 'code' | 'name'>, file: File) => {
    const form = new FormData()
    form.append('applicationId', applicationId)
    form.append('documentType', document.code)
    form.append('documentTypeName', JSON.stringify(document.name))
    form.append('file', file, file.name)
    return apiJson<DocumentInfo>('/documents', { method: 'POST', body: form })
  },
  // A unified list (sort uploadedAt|fileName|size, f.documentType); one page of 100 covers an application's uploads.
  byApplication: (applicationId: string, signal?: AbortSignal) => fetchAll<DocumentInfo>(`/documents/by-application/${enc(applicationId)}`, signal, { sort: ['-uploadedAt'] }),
  /** Fetch with the bearer token and save via a temporary blob URL (a plain link would not carry the token). */
  download: async (doc: Pick<DocumentInfo, 'id' | 'fileName'>) => {
    const res = await apiFetch(`/documents/${enc(doc.id)}/content`)
    const blob = await res.blob()
    const url = URL.createObjectURL(blob)
    const a = document.createElement('a')
    a.href = url
    a.download = doc.fileName
    document.body.appendChild(a)
    a.click()
    a.remove()
    setTimeout(() => URL.revokeObjectURL(url), 10_000)
  },
}

/* Notifications */
export const notificationsApi = {
  mine: (page = 1, pageSize = 20, signal?: AbortSignal) => apiJson<NotificationPage>('/notifications/mine', { signal, query: { page, pageSize } }),
  markRead: (id: string) => apiJson<void>(`/notifications/${enc(id)}/read`, { method: 'POST' }),
  markAllRead: () => apiJson<void>('/notifications/read-all', { method: 'POST' }),
}

/* Access */
export const accessApi = {
  me: (signal?: AbortSignal) => apiJson<AccessMe>('/access/me', { signal }),
  permissions: (signal?: AbortSignal) => fetchAll<Permission>('/access/permissions', signal),
  roles: (signal?: AbortSignal) => fetchAll<Role>('/access/roles', signal, { sort: ['name'] }),
  createRole: (body: RoleInput) => apiJson<Role>('/access/roles', { method: 'POST', body }),
  updateRole: (id: string, body: RoleInput) => apiJson<Role>(`/access/roles/${enc(id)}`, { method: 'PUT', body }),
  deleteRole: (id: string) => apiJson<void>(`/access/roles/${enc(id)}`, { method: 'DELETE' }),
  assignments: (roleId?: string, signal?: AbortSignal) => fetchAll<Assignment>('/access/assignments', signal, { filters: roleId ? { roleId: [roleId] } : {} }),
  assign: (body: AssignmentInput) => apiJson<Assignment>('/access/assignments', { method: 'POST', body }),
  unassign: (id: string) => apiJson<void>(`/access/assignments/${enc(id)}`, { method: 'DELETE' }),
  /** The staff directory (searchable by every staff member; managed with access.assignments.manage). */
  staff: (query: ListQuery, signal?: AbortSignal) => fetchList<StaffMember>('/access/staff', query, signal),
  addStaff: (body: StaffMemberInput) => apiJson<StaffMember>('/access/staff', { method: 'POST', body }),
  updateStaff: (id: string, body: StaffMemberInput) => apiJson<StaffMember>(`/access/staff/${enc(id)}`, { method: 'PUT', body }),
  setStaffActive: (id: string, isActive: boolean) => apiJson<StaffMember>(`/access/staff/${enc(id)}/active`, { method: 'PUT', body: { isActive } }),
  /** The audit log: every saved change on the platform, newest first. */
  audit: (query: ListQuery, signal?: AbortSignal) => fetchList<AuditEntry>('/access/audit', query, signal),
  auditEntry: (id: string, signal?: AbortSignal) => apiJson<AuditEntryDetail>(`/access/audit/${enc(id)}`, { signal }),
  /** Entries moved out of the log by the retention policy (same fields, read-only). */
  auditArchive: (query: ListQuery, signal?: AbortSignal) => fetchList<AuditEntry>('/access/audit/archive', query, signal),
  auditArchivedEntry: (id: string, signal?: AbortSignal) => apiJson<AuditEntryDetail>(`/access/audit/archive/${enc(id)}`, { signal }),
  auditRetention: (signal?: AbortSignal) => apiJson<AuditRetention>('/access/audit/retention', { signal }),
  updateAuditRetention: (body: { keepYears: number; archiveYears: number | null }) => apiJson<AuditRetention>('/access/audit/retention', { method: 'PUT', body }),
  applyAuditRetention: () => apiJson<AuditRetentionRun>('/access/audit/retention/apply', { method: 'POST' }),
}

/* Localization (languages, UI strings, notification templates) */

/** Request body uses direction 'Ltr' | 'Rtl'. */
const toLanguageInput = ({ dir, ...rest }: AdminLanguage) => ({ ...rest, direction: dir === 'rtl' ? 'Rtl' : 'Ltr' })

export const localizationApi = {
  adminLanguages: (signal?: AbortSignal) => fetchAll<AdminLanguage>('/localization/admin/languages', signal),
  createLanguage: (lang: AdminLanguage) => apiJson<AdminLanguage>('/localization/admin/languages', { method: 'POST', body: toLanguageInput(lang) }),
  updateLanguage: (code: string, lang: AdminLanguage) => apiJson<AdminLanguage>(`/localization/admin/languages/${enc(code)}`, { method: 'PUT', body: toLanguageInput(lang) }),
  deleteLanguage: (code: string) => apiJson<void>(`/localization/admin/languages/${enc(code)}`, { method: 'DELETE' }),
  createCurrency: (c: AdminCurrency) => apiJson<AdminCurrency>('/localization/admin/currencies', { method: 'POST', body: c }),
  updateCurrency: (code: string, c: AdminCurrency) => apiJson<AdminCurrency>(`/localization/admin/currencies/${enc(code)}`, { method: 'PUT', body: c }),
  deleteCurrency: (code: string) => apiJson<void>(`/localization/admin/currencies/${enc(code)}`, { method: 'DELETE' }),
  translations: (q: TranslationQuery, signal?: AbortSignal) =>
    apiJson<PagedResult<TranslationItem>>('/localization/admin/translations', { signal, query: { 'f.namespace': q.namespace, q: q.q, 'f.missing': q.missing, page: q.page ?? 1, pageSize: q.pageSize ?? 50 } }),
  saveTranslation: (namespace: string, key: string, values: Record<string, string>) =>
    apiJson<TranslationItem>(`/localization/admin/translations/${enc(namespace)}/${enc(key)}`, { method: 'PUT', body: { values } }),
  deleteTranslation: (namespace: string, key: string) => apiJson<void>(`/localization/admin/translations/${enc(namespace)}/${enc(key)}`, { method: 'DELETE' }),
  exportTranslations: (namespace: string, lang: string) => apiJson<Record<string, string>>(`/localization/admin/translations/export/${enc(namespace)}/${enc(lang)}`),
  importTranslations: (namespace: string, lang: string, data: Record<string, string>) =>
    apiJson<unknown>(`/localization/admin/translations/import/${enc(namespace)}/${enc(lang)}`, { method: 'POST', body: data }),
  stats: (signal?: AbortSignal) => fetchAll<TranslationStat>('/localization/admin/stats', signal, { sort: ['namespace'] }),
}

// ---- portal polish ----
/** A citizen's unsaved application form, kept on the server per service (deleted when the application is submitted). */
export interface ApplicationDraft {
  serviceId: string
  data: Record<string, unknown>
  onBehalfOfEntityId: string | null
  updatedAt: string
}

export interface ApplicationDraftSummary {
  serviceId: string
  serviceName: Record<string, string>
  updatedAt: string
}

export const draftsApi = {
  mine: (signal?: AbortSignal) => apiJson<ApplicationDraftSummary[]>('/applications/drafts', { signal }),
  /** The draft for a service, or null when there is none. */
  get: async (serviceId: string, signal?: AbortSignal): Promise<ApplicationDraft | null> => {
    try {
      return await apiJson<ApplicationDraft>(`/applications/drafts/${enc(serviceId)}`, { signal })
    } catch (err) {
      if (err instanceof ApiError && err.status === 404) return null
      throw err
    }
  },
  save: (serviceId: string, data: Record<string, unknown>, onBehalfOfEntityId?: string) =>
    apiJson<ApplicationDraft>(`/applications/drafts/${enc(serviceId)}`, { method: 'PUT', body: { data, onBehalfOfEntityId: onBehalfOfEntityId || undefined } }),
  remove: (serviceId: string) => apiJson<void>(`/applications/drafts/${enc(serviceId)}`, { method: 'DELETE' }),
}

export type PageFeedbackReason = 'NotFound' | 'HardToUnderstand' | 'TechnicalProblem' | 'Other'

/** "Was this page helpful?" (Customer Pulse): public, stored by the platform. */
export const feedbackApi = {
  send: (body: { pagePath: string; helpful: boolean; reason?: PageFeedbackReason; comment?: string; language: string }) =>
    apiJson<void>('/content/feedback', { method: 'POST', body }),
}
// ---- end portal polish ----

// ---- back office polish ----
import { listQuery, toListParams, type ListQuery, type ListResult } from '../lib/listQuery'
import type { HumanTask as BoHumanTask, ProcessUsage as BoProcessUsage, QueueLeader as BoQueueLeader, QueueOverview as BoQueueOverview, TaskCounts as BoTaskCounts, L as BoL } from './types'

type Row = Record<string, unknown>

const valueAt = (row: unknown, field: string): unknown =>
  field.split('.').reduce<unknown>((v, k) => (v && typeof v === 'object' ? (v as Row)[k] : undefined), row)

const textOf = (v: unknown): string =>
  v === null || v === undefined ? '' : typeof v === 'object' ? Object.values(v as Row).map(textOf).join(' ') : String(v)

/**
 * Applies a list query to a plain array: the fallback while an endpoint still returns everything (the server contract
 * does the same work for migrated endpoints). Search matches any text in the row; filters compare case-insensitively.
 */
export function listLocally<T>(rows: readonly T[], query: ListQuery, fieldOf: (row: T, field: string) => unknown = valueAt): ListResult<T> {
  const q = query.q.trim().toLocaleLowerCase()
  let out = rows.filter((row) => !q || textOf(row).toLocaleLowerCase().includes(q))
  for (const [field, values] of Object.entries(query.filters)) {
    if (!values.length) continue
    const wanted = new Set(values.map((v) => v.toLowerCase()))
    out = out.filter((row) => wanted.has(textOf(fieldOf(row, field)).toLowerCase()))
  }
  for (const [field, range] of Object.entries(query.ranges)) {
    out = out.filter((row) => {
      const v = textOf(fieldOf(row, field)).slice(0, 10)
      return (!range.from || v >= range.from) && (!range.to || v <= range.to)
    })
  }
  const facets = Object.fromEntries(
    query.facets.map((field) => {
      const counts = new Map<string, number>()
      for (const row of out) {
        const v = textOf(fieldOf(row, field))
        if (v) counts.set(v, (counts.get(v) ?? 0) + 1)
      }
      return [field, [...counts].map(([value, count]) => ({ value, count })).sort((a, b) => b.count - a.count)]
    }),
  )
  if (query.sort.length) {
    const collator = new Intl.Collator(undefined, { numeric: true, sensitivity: 'base' })
    out = [...out].sort((a, b) => {
      for (const s of query.sort) {
        const desc = s.startsWith('-')
        const field = desc ? s.slice(1) : s
        const c = collator.compare(textOf(fieldOf(a, field)), textOf(fieldOf(b, field)))
        if (c !== 0) return desc ? -c : c
      }
      return 0
    })
  }
  const start = (query.page - 1) * query.pageSize
  return { items: out.slice(start, start + query.pageSize), page: query.page, pageSize: query.pageSize, totalCount: out.length, facets }
}

/** Fetches a list endpoint with the shared list contract (q, sort, page, pageSize, f.<field>, facets): always server-side. */
export async function fetchList<T>(
  path: string,
  query: ListQuery,
  signal?: AbortSignal,
  extra: Record<string, string | number | undefined> = {},
  // Kept for call compatibility; listing always happens on the server.
  _fieldOf?: (row: T, field: string) => unknown,
): Promise<ListResult<T>> {
  return apiJson<ListResult<T>>(path, { signal, query: { ...extra, ...toListParams(query) } })
}

/**
 * Every row of a list, page by page from the server (100 per page, the contract's maximum), for genuinely small closed
 * lists (languages, permissions…) and code that needs every row. Anything that can grow is listed with fetchList or
 * picked with a server-searched combobox instead.
 */
export async function fetchAll<T>(path: string, signal?: AbortSignal, query: Partial<ListQuery> = {}, extra: Record<string, string | number | undefined> = {}): Promise<T[]> {
  const rows: T[] = []
  for (let page = 1; ; page++) {
    const result = await fetchList<T>(path, listQuery({ ...query, page, pageSize: 100 }), signal, extra)
    rows.push(...result.items)
    if (rows.length >= result.totalCount || result.items.length === 0) return rows
  }
}

/** Task inbox: server-side list, tab counts, and "claim the next task". */
export const taskInboxApi = {
  list: (scope: 'mine' | 'available' | 'all', query: ListQuery, signal?: AbortSignal) => fetchList<BoHumanTask>('/workflow/tasks', query, signal, { scope }),
  counts: (signal?: AbortSignal) => apiJson<BoTaskCounts>('/workflow/tasks/counts', { signal }),
  /** Claims the next available task in my queues (earliest due first); null when there is none. */
  next: async (): Promise<BoHumanTask | null> => {
    try {
      return await apiJson<BoHumanTask>('/workflow/tasks/next', { method: 'POST' })
    } catch (err) {
      if (err instanceof ApiError && err.status === 404) return null
      throw err
    }
  },
}

export const queueAdminApi = {
  /** Queue names and workload for labels (one page of up to 100; the Queues page lists with fetchList). */
  list: (signal?: AbortSignal) => fetchAll<BoQueueOverview>('/workflow/queues', signal, { sort: ['queue'] }),
  save: (queue: string, input: { name?: BoL | null; leaders: BoQueueLeader[] }) =>
    apiJson<BoQueueOverview>(`/workflow/queues/${encodeURIComponent(queue)}`, { method: 'PUT', body: input }),
}

export const processUsagesApi = {
  /** Processes that use a connection (`connector`) or a certificate layout (`certificateTemplate`). */
  find: async (by: { connector?: string; certificateTemplate?: string }, signal?: AbortSignal): Promise<BoProcessUsage[]> => {
    return fetchAll<BoProcessUsage>('/workflow/processes/usages', signal, {
      sort: ['processId'],
      filters: { ...(by.connector ? { connector: [by.connector] } : {}), ...(by.certificateTemplate ? { certificateTemplate: [by.certificateTemplate] } : {}) },
    })
  },
}
// ---- end back office polish ----
