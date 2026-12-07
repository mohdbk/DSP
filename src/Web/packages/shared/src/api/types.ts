/* DSP gateway API contract v1 (docs/api-contract.md). JSON camelCase, string enums. */

/** Localised text keyed by language code ("ar", "en", later "ur", "fr"...). Every required language must be present. */
export type L = Record<string, string>

/* ------------------------------------------------------------------ Catalog */

export type Audience = 'individuals' | 'businesses' | 'government'
export const AUDIENCES: Audience[] = ['individuals', 'businesses', 'government']
export type ServiceType = 'procedural' | 'informational' | 'inquiry'
export type TimeUnit = 'instant' | 'minutes' | 'hours' | 'workingDays' | 'days'
/** Code of the "application-channels" reference list (website, smart-app, service-centre, …). */
export type Channel = string
export type FeeType = 'none' | 'fixed' | 'from'
export type StepActor = 'applicant' | 'entity'
export type ApplicationMode = 'internal' | 'external'

export interface ProcessingTime {
  value?: number
  unit: TimeUnit | (string & {})
  note?: L
}

export interface FeeSummary {
  type: FeeType
  amount?: number
  currency: string
}

export interface ServiceDocumentItem {
  code: string
  name: L
  mandatory: boolean
  subItems?: L[]
  // ---- portal polish ----
  /** Optional explanation shown under the document name (the name stays a short checklist label). */
  description?: L
  // ---- end portal polish ----
}

export interface DocumentGroup {
  title: L
  condition?: L | null
  documents: ServiceDocumentItem[]
}

/** JSON Schema (draft-07) + RJSF UI schema. */
export interface ApplicationForm {
  schema: Record<string, unknown>
  uiSchema: Record<string, unknown>
  /** On an application: the service's terms its data must meet to be resubmitted (the service's `application.rules`). */
  rules?: SubmissionRule[] | null
}

/** One test of a form field (slash-separated path, e.g. "renewal/years"). */
export interface RuleCondition {
  field: string
  operator: ConditionOperator
  value?: string | null
}

/** A term an application must meet before it can be submitted; the citizen sees `message` when it is not met. */
export interface SubmissionRule {
  conditions: RuleCondition[]
  match?: ConditionMatch
  message: L
}

/** The JSON document stored per service version. */
export interface ServiceDocument {
  code: string
  slug: string
  name: L
  summary: L
  description: L
  topic: string
  audiences: Audience[]
  serviceType?: ServiceType
  /** Codes of the "applicant-types" reference list (shown as tags). */
  applicantTypes?: string[]
  /** Optional conditions on who can apply, beyond the applicant types. */
  eligibleApplicants?: L
  processingTime?: ProcessingTime
  fees: {
    summary: FeeSummary
    groups?: { title: L; items: { label: L; amount: number }[] }[]
    fines?: { text: L; amounts?: number[] }[]
  }
  channels?: Channel[]
  availability?: L
  requirements?: L[]
  documentGroups?: DocumentGroup[]
  steps?: { actor: StepActor; text: L }[]
  outputs?: L[]
  legalBasis?: L[]
  termsAndConditions?: L
  faqs?: { question: L; answer: L }[]
  relatedServices?: string[]
  sdgs?: number[]
  contact?: { phone?: string; email?: string }
  isMostRequested?: boolean
  icon?: string
  searchKeywords?: Record<string, string[]>
  application: {
    mode: ApplicationMode
    externalUrl?: string | null
    requiresLogin?: boolean
    // ---- portal polish ----
    /** Name of the platform an external service continues on (shown before handing off). */
    platformName?: L | null
    // ---- end portal polish ----
    form?: ApplicationForm
    workflow?: { definitionId?: string }
    /**
     * Registry hints for the portal: the type of existing item the service is about (e.g. "trade-licence" for a renewal
     * or a new branch) and whether choosing one is required.
     */
    registry?: { itemType?: string; itemRequired?: boolean }
    /** Terms checked before the application can be submitted (and again when it is resubmitted). */
    rules?: SubmissionRule[]
  }
}

export interface Topic {
  slug: string
  name: L
  icon?: string
  order: number
  serviceCount: number
}

export type TopicInput = Omit<Topic, 'serviceCount'>

export interface ServiceSummary {
  id: string
  code: string
  slug: string
  version: number
  name: L
  summary: L
  topic: { slug: string; name: L }
  audiences: string[]
  feeSummary: FeeSummary
  processingTime?: ProcessingTime
  channels: string[]
  isMostRequested: boolean
  icon?: string
  applicationMode: ApplicationMode
  updatedAt: string
}

export interface PublishedService {
  id: string
  version: number
  publishedAt: string
  isActive: boolean
  document: ServiceDocument
}

export interface AdminServiceSummary {
  id: string
  code: string
  slug: string
  name: L
  topic: string
  isActive: boolean
  publishedVersion?: number
  draftVersion?: number
  updatedAt: string
  updatedBy: string
  /** Not listed in the catalogue (applied for from elsewhere, e.g. entity registration from the profile). */
  isHidden?: boolean
}

export type VersionState = 'Draft' | 'Published' | 'Retired'

export interface ServiceVersion {
  version: number
  state: VersionState
  document: ServiceDocument
  createdAt: string
  createdBy: string
  publishedAt?: string
  publishedBy?: string
}

export interface AdminService {
  id: string
  code: string
  slug: string
  isActive: boolean
  published?: ServiceVersion
  draft?: ServiceVersion
  versions: Omit<ServiceVersion, 'document'>[]
}

/* ------------------------------------------------------------------ Applications */

export type ApplicationStatus = 'Submitted' | 'PendingPayment' | 'UnderReview' | 'ReturnedForCorrection' | 'Approved' | 'Rejected' | 'Cancelled'
export const APPLICATION_STATUSES: ApplicationStatus[] = ['Submitted', 'PendingPayment', 'UnderReview', 'ReturnedForCorrection', 'Approved', 'Rejected', 'Cancelled']
export const FINAL_STATUSES: ReadonlySet<ApplicationStatus> = new Set(['Approved', 'Rejected', 'Cancelled'])

export type ApplicationPaymentStatus = 'NotRequired' | 'Pending' | 'Paid'
export type PaymentStatus = 'Pending' | 'Paid' | 'Failed'

/** A reason given with a decision (an item of a reference list such as rejection-reasons), labelled per language. */
export interface DecisionReason {
  code: string
  label: L
}

export interface ActionRequired {
  type: 'Pay' | 'Correct'
  note?: string
  /** Correct: the reasons the officer gave. */
  reasons?: DecisionReason[]
  /** Correct: the form fields (top-level property names) to correct; empty = the whole form. */
  fields?: string[]
}

export interface ApplicationSummary {
  id: string
  referenceNumber: string
  serviceId: string
  serviceName: L
  status: ApplicationStatus
  paymentStatus: ApplicationPaymentStatus
  amountDue?: number
  currency: string
  actionRequired?: ActionRequired
  submittedAt: string
  updatedAt: string
  /** Name of the organisation applied for (summary), when not the applicant themselves. */
  onBehalfOf?: L | null
  /** The process's own name for the status (officers' name in the back office, the applicant's in the portal); absent = the stage's name. */
  statusName?: L | null
}

export interface HistoryEntry {
  status: ApplicationStatus
  at: string
  note?: string
  changedBy?: string
  /** Reasons given with this status (e.g. rejection reasons). */
  reasons?: DecisionReason[]
  /** The process's own name for this status, when it set one. */
  statusName?: L | null
}

/** Detail: the organisation applied for, at the profile version current at submission. */
export interface OnBehalfOf {
  organizationId: string
  version: number
  name: L
}

/** The registry item an application is about (renewal, amendment, branch of…). */
export interface SubjectItem {
  itemId: string
  number: string
  typeCode: string
}

export interface ApplicationDetail extends Omit<ApplicationSummary, 'onBehalfOf'> {
  onBehalfOf?: OnBehalfOf | null
  subjectItem?: SubjectItem | null
  /** Citizen view: false when the citizen may follow but not correct, pay or cancel (an organisation's application, service not authorised). */
  canManage?: boolean
  /** Citizen view of an organisation's application: the representative who submitted it. */
  submittedBy?: L | null
  serviceVersion: number
  data: Record<string, unknown>
  form: ApplicationForm
  documentGroups?: DocumentGroup[]
  paymentId?: string
  history: HistoryEntry[]
}

export interface CreateApplicationResponse {
  id: string
  referenceNumber: string
  status: ApplicationStatus
}

export interface Applicant {
  userId: string
  name: L
  emiratesId?: string
  email?: string
}

export interface BackofficeApplicationSummary extends ApplicationSummary {
  applicant?: Applicant
  applicantName?: L
  applicantEmiratesId?: string
}

export interface BackofficeApplicationDetail extends ApplicationDetail {
  applicant: Applicant
  workflowInstanceId?: string
  /** What the applicant sees for the current status, when the process names it. */
  applicantStatusName?: L | null
}

export interface PagedResult<T> {
  items: T[]
  page: number
  pageSize: number
  totalCount: number
}

export interface BackofficeApplicationQuery {
  status?: ApplicationStatus | ''
  serviceId?: string
  q?: string
  /** Dynamic data filters: path -> value (sent as field.{path}=value). */
  fields?: Record<string, string>
  page?: number
  pageSize?: number
}

export interface DashboardStats {
  countsByStatus: Partial<Record<ApplicationStatus, number>>
  submittedToday: number
  awaitingReview: number
}

/* ------------------------------------------------------------------ Workflow tasks */

export type TaskStatus = 'Open' | 'Claimed' | 'Completed' | 'Cancelled'
export type TaskScope = 'mine' | 'available' | 'all'

export interface TaskOutcome {
  code: string
  label: L
  requiresNote: boolean
  style: 'primary' | 'secondary' | 'danger'
  /** Reference list the officer picks reasons from. */
  reasonList?: string | null
  reasonsRequired?: boolean
  /** The officer chooses which parts of the form the citizen must correct. */
  selectFields?: boolean
}

export interface HumanTask {
  id: string
  title: L
  instructions?: L
  applicationId: string
  referenceNumber: string
  serviceName: L
  queue: string
  status: TaskStatus
  assigneeId?: string
  assigneeName?: L
  outcomes: TaskOutcome[]
  outcome?: string
  note?: string
  createdAt: string
  dueAt?: string
  completedAt?: string
  /** When the task starts showing as due soon. */
  warnAt?: string | null
  slaState?: SlaState
  escalatedAt?: string | null
  /** The queue the task was in before it was escalated. */
  escalatedFrom?: string | null
  /** The process step that created the task. */
  stepId?: string | null
  /** Audit trail, oldest first. */
  history?: TaskEvent[]
  /** Reasons given with the decision. */
  reasons?: DecisionReason[]
  /** Form fields returned for correction with the decision. */
  correctionFields?: string[]
}

export type TaskEventAction = 'Created' | 'Claimed' | 'Released' | 'Assigned' | 'AssignmentSkipped' | 'Escalated' | 'Completed' | 'TimedOut' | 'Cancelled'

export interface TaskEvent {
  action: TaskEventAction | string
  at: string
  by?: string | null
  to?: string | null
  note?: string | null
}

export type BulkTaskAction = 'Assign' | 'Release'

export interface BulkTaskResult {
  id: string
  succeeded: boolean
  error?: string | null
}

export interface QueueLeader {
  userId: string
  name: L
}

export interface QueueSettings {
  queue: string
  leaders: QueueLeader[]
  updatedAt?: string | null
  updatedBy?: string | null
}

export type SlaState = 'None' | 'OnTrack' | 'DueSoon' | 'Overdue'

/* ------------------------------------------------------------------ Payments, documents, notifications */

export interface Payment {
  id: string
  applicationId: string
  applicationReference?: string
  amount: number
  currency: string
  status: PaymentStatus
  transactionReference?: string
  paidAt?: string
}

export interface DocumentInfo {
  id: string
  applicationId: string
  documentType: string
  documentTypeName?: L
  fileName: string
  contentType: string
  size: number
  uploadedAt: string
}

export interface NotificationItem {
  id: string
  /** Application status that triggered it (Submitted, PendingPayment, ... Cancelled) or "Custom". */
  type?: string
  title: L
  body: L
  applicationId?: string
  referenceNumber?: string
  createdAt: string
  readAt?: string
}

export interface NotificationPage {
  items: NotificationItem[]
  unreadCount: number
  page?: number
  pageSize?: number
  totalCount?: number
}

/* ------------------------------------------------------------------ Access */

export interface AccessMe {
  userId: string
  name: string
  groups: string[]
  roles: string[]
  permissions: string[]
}

export interface Permission {
  code: string
  group: string
  name: L
}

export interface Role {
  id: string
  code: string
  name: L
  description?: L
  permissions: string[]
  isSystem: boolean
  assignmentCount: number
}

export interface RoleInput {
  code: string
  name: L
  description?: L
  permissions: string[]
}

export type PrincipalType = 'User' | 'Group'

export interface Assignment {
  id: string
  roleId: string
  roleCode: string
  principalType: PrincipalType
  principalId: string
  principalName: string
  createdAt: string
  createdBy: string
}

/** A back-office user in the staff directory (recorded at sign-in, or added by an administrator). */
export interface StaffMember {
  id: string
  /** The id tasks and role assignments use (UPN or subject). */
  userId: string
  name: L
  email?: string | null
  groups: string[]
  source: 'SignIn' | 'Added'
  /** Hidden members stay in history but are not offered in pickers. */
  isActive: boolean
  createdAt: string
  createdBy: string
  lastSeenAt?: string | null
}

export interface StaffMemberInput {
  userId?: string
  name: L
  email?: string | null
}

export interface AssignmentInput {
  roleId: string
  principalType: PrincipalType
  principalId: string
  principalName: string
}

/* ------------------------------------------------------------------ Localization (admin) */

/** GET /api/localization/admin/languages item (POST/PUT send `direction: 'Ltr' | 'Rtl'` instead of `dir`). */
/** A currency as the back office manages it (Localization service). */
export interface AdminCurrency {
  code: string
  names: L
  units: L
  /** Sign shown on screen instead of the unit (e.g. U+20C3, the UAE dirham sign); empty for none. */
  symbol?: string | null
  decimals: number
  isEnabled: boolean
  isDefault: boolean
  sortOrder: number
}

export interface AdminLanguage {
  code: string
  nativeName: string
  englishName: string
  dir: 'ltr' | 'rtl'
  isEnabled: boolean
  isRequired: boolean
  isDefault: boolean
  sortOrder: number
}

export interface TranslationItem {
  namespace: string
  key: string
  /** Text per language code. */
  values: Record<string, string>
  updatedAt?: string
  updatedBy?: string
}

export interface TranslationQuery {
  namespace?: string
  q?: string
  /** Language code: only keys missing a value in this language. */
  missing?: string
  page?: number
  pageSize?: number
}

/** One row of GET /api/localization/admin/stats: keys per namespace and how many are translated per language. */
export interface TranslationStat {
  namespace: string
  totalKeys: number
  translatedByLanguage: Record<string, number>
}

/* ------------------------------------------------------------------ Errors */

/** RFC 7807 problem details (+ DSP `code`, `traceId`). */
export interface ProblemDetails {
  type?: string
  title?: string
  status?: number
  detail?: string
  instance?: string
  code?: string
  traceId?: string
  errors?: Record<string, string[]>
}

/* ------------------------------------------------------------------ Workflows a service can run (Catalog) */

/** A platform (code-first) workflow or a published Service Studio process. */
export interface WorkflowOption {
  id: string
  name: L
  description?: L
  kind: 'Platform' | 'Process'
  isActive: boolean
  publishedVersion?: number
}

/* ------------------------------------------------------------------ Service Studio processes (docs/process-format.md) */

export type ProcessStepType = 'status' | 'payment' | 'task' | 'waitForResubmission' | 'notification' | 'condition' | 'parallel' | 'join' | 'registry' | 'wait' | 'rest' | 'certificate'

/** Working units follow the back-office working calendar (working days, hours, holidays); hours and days are calendar time. */
export type DurationUnit = 'hours' | 'days' | 'workingHours' | 'workingDays'
export const DURATION_UNITS: DurationUnit[] = ['hours', 'days', 'workingHours', 'workingDays']

export interface ProcessDuration {
  amount: number
  unit: DurationUnit
}

/** A task's service level: due time, optional warning before it, and the queue that takes over when overdue. */
export interface TaskSla {
  due: ProcessDuration
  warnBefore?: ProcessDuration | null
  escalateTo?: string | null
}

/** Exit port taken when a step's time-out passes (payment, resubmission, task). */
export const TIMED_OUT_PORT = 'TimedOut'
export type JoinMode = 'all' | 'any' | 'count' | 'vote'
export type ConditionOperator = 'equal' | 'notEqual' | 'greaterThan' | 'greaterThanOrEqual' | 'lessThan' | 'lessThanOrEqual' | 'contains' | 'isSet' | 'isNotSet'
/** How several conditions combine: every one must hold (all) or at least one (any). */
export type ConditionMatch = 'all' | 'any'

/**
 * `<fact> <operator> <value>`. Fact "field" tests the application data at `field` (slash path, e.g. renewal/years);
 * fact "taskOutcome" tests the outcome of the latest completed task of `step`. isSet / isNotSet take no value.
 */
export interface ProcessCondition {
  fact: string
  operator: ConditionOperator
  value?: string | null
  field?: string | null
  step?: string | null
}
export type OutcomeStyle = 'primary' | 'secondary' | 'danger'

interface ProcessStepBase {
  id: string
  label?: L
  position?: { x: number; y: number }
}

export interface StatusStep extends ProcessStepBase {
  type: 'status'
  status: string
  /** One of the process's own statuses under `status`; omitted = the stage's standard name. */
  statusCode?: string | null
  includeTaskNote?: boolean
  next?: string | null
}

export interface PaymentStep extends ProcessStepBase {
  type: 'payment'
  amount?: number | null
  currency?: string | null
  /** Path of a number in the application data to multiply the amount by (e.g. renewal/years: a fee per year). */
  quantityField?: string | null
  /** Stop waiting for the payment after this long and continue at onTimeout. */
  timeout?: ProcessDuration | null
  onTimeout?: string | null
  next?: string | null
}

export interface TaskStepOutcome {
  code: string
  label: L
  requiresNote?: boolean
  style?: OutcomeStyle
  next?: string | null
  /** Reference list code the officer picks reasons from (e.g. rejection-reasons). */
  reasonList?: string | null
  /** At least one reason must be picked. */
  reasonsRequired?: boolean
  /** The officer chooses which parts of the form the citizen must correct. */
  selectFields?: boolean
}

export interface TaskStep extends ProcessStepBase {
  type: 'task'
  title: L
  instructions?: L
  queue: string
  /** Legacy SLA in calendar hours (use `sla`). */
  dueInHours?: number | null
  sla?: TaskSla | null
  /** Stop waiting for a decision after this long: the task is cancelled and the process continues at onTimeout. */
  timeout?: ProcessDuration | null
  onTimeout?: string | null
  /** Who gets the task; omitted = the queue. Falls back to the queue when the rule finds nobody. */
  assignment?: TaskAssignment | null
  outcomes: TaskStepOutcome[]
}

export type AssignmentRule = 'queue' | 'sameOfficerAs' | 'leaderOf'

/** sameOfficerAs: the officer who completed `step` for this application; leaderOf: the least busy team leader of the queue that handled `step`. */
export interface TaskAssignment {
  rule: AssignmentRule
  step?: string | null
}

export interface WaitForResubmissionStep extends ProcessStepBase {
  type: 'waitForResubmission'
  timeout?: ProcessDuration | null
  onTimeout?: string | null
  next?: string | null
}

/** Waits for a period (calendar or working time), then continues. */
export interface WaitStep extends ProcessStepBase {
  type: 'wait'
  duration: ProcessDuration
  next?: string | null
}

export interface NotificationStep extends ProcessStepBase {
  type: 'notification'
  notificationType: string
  /** applicant (default) or representatives: every active representative of the organisation applied for. */
  audience?: NotificationAudience
  title: L
  body: L
  next?: string | null
}

export type NotificationAudience = 'applicant' | 'representatives'

export type TermUnit = 'years' | 'months'

export type RegistryAction = 'issue' | 'renew' | 'amend' | 'suspend' | 'resume' | 'revoke' | 'cancel' | 'registerEntity' | 'addRepresentative' | 'removeRepresentative' | 'transferOwnership'

/** Registry actions that change who represents the entity the application is for. */
export const representativeActions: readonly RegistryAction[] = ['addRepresentative', 'removeRepresentative', 'transferOwnership']

/** Issues a registry item to whoever the application is for, or changes the item the application is about. */
export interface RegistryStep extends ProcessStepBase {
  type: 'registry'
  action: RegistryAction
  /** Issue only: item type code. */
  itemType?: string | null
  /** Issue only: the new item belongs to the item the application is about (e.g. a branch under its licence). */
  underSubjectItem?: boolean
  /** Issue / renew: term in months (empty = the type's default validity). */
  months?: number | null
  /** Issue / renew: path of a number in the application data giving the term the applicant chose (overrides months). */
  termField?: string | null
  termUnit?: TermUnit
  /** Status changes: reason for the item history. */
  note?: string | null
  /** Transfer ownership: the role code the previous owner keeps (empty = they leave the entity). */
  previousOwnerRole?: string | null
  next?: string | null
}

export type RestMethod = 'get' | 'post' | 'put'

/**
 * Calls an external system through a connector and saves its answer `{ status, ok, body, error }` for later conditions
 * (fact "stepResult"). Path and body string values may contain `{field:slash/path}` / `{fact:code}` placeholders.
 * Any failure (unreachable, timed out, an error status not in `acceptStatuses`) leaves through `onError` (required).
 */
export interface RestStep extends ProcessStepBase {
  type: 'rest'
  connector: string
  method?: RestMethod
  path: string
  body?: Record<string, unknown> | null
  acceptStatuses?: number[] | null
  /** Extra attempts after a transient failure (no answer, 408, 429, 502–504), 0–5. */
  retries?: number
  next?: string | null
  onError?: string | null
}

/** An external system processes can call (managed in the back office). Header values may be "{secret:Config:Key}". */
export interface RestConnector {
  code: string
  name: L
  baseUrl: string
  headers: Record<string, string>
  timeoutSeconds: number
  isActive: boolean
  updatedAt: string
  updatedBy: string
}

export interface RestConnectorInput {
  name: L
  baseUrl: string
  headers: Record<string, string>
  timeoutSeconds: number
}

export interface RestTestResult {
  status: number
  succeeded: boolean
  body?: string | null
  error?: string | null
}

export interface ConditionStep extends ProcessStepBase {
  type: 'condition'
  /** Single condition (older processes). The Studio always saves `conditions` + `match`. */
  condition?: ProcessCondition | null
  /** 1–10 conditions combined by `match` (default all). */
  conditions?: ProcessCondition[] | null
  match?: ConditionMatch
  then?: string | null
  else?: string | null
}

/** Starts several branches at once; each branch is a chain of steps that ends at `join`. */
export interface ParallelStep extends ProcessStepBase {
  type: 'parallel'
  branches: Array<{ id: string; label?: L; next?: string | null }>
  join: string
}

/** Closes a parallel step: all | any | count (with `count`) | vote (approvals of `approveOutcomes`, `required` of them). */
export interface JoinStep extends ProcessStepBase {
  type: 'join'
  mode: JoinMode
  count?: number | null
  approveOutcomes?: string[]
  required?: number | null
  next?: string | null
  approved?: string | null
  rejected?: string | null
}

/** Issues a certificate (PDF with a verification QR code) from a layout managed in the back office, then continues. */
export interface CertificateStep extends ProcessStepBase {
  type: 'certificate'
  template: string
  next?: string | null
}

export type ProcessStep = StatusStep | PaymentStep | TaskStep | WaitForResubmissionStep | NotificationStep | ConditionStep | ParallelStep | JoinStep | RegistryStep | WaitStep | RestStep | CertificateStep

export interface ProcessDefinition {
  format: number
  id: string
  name: L
  description?: L
  start: string
  steps: ProcessStep[]
  /** The process's own statuses, each under a fixed stage, with a name for officers and one for applicants. */
  statuses?: ProcessStatusDefinition[]
}

export interface ProcessStatusDefinition {
  /** kebab-case, unique in the process */
  code: string
  /** The fixed stage: PendingPayment, UnderReview, ReturnedForCorrection, Approved, Rejected or Cancelled. */
  stage: string
  internalName: L
  externalName: L
}

export interface ProcessIssue {
  severity: 'Error' | 'Warning'
  code: string
  message: string
  stepId?: string
  field?: string
}

export interface ProcessValidation {
  issues: ProcessIssue[]
  isValid: boolean
}

export interface ProcessSummary {
  id: string
  name: L
  description?: L
  isActive: boolean
  publishedVersion?: number
  publishedAt?: string
  draftVersion?: number
  updatedAt: string
  updatedBy: string
}

export interface ProcessVersion {
  version: number
  state: VersionState
  engineVersion?: number
  createdAt: string
  createdBy: string
  publishedAt?: string
  publishedBy?: string
  definition?: ProcessDefinition
}

export interface Process {
  summary: ProcessSummary
  versions: ProcessVersion[]
  draft?: ProcessDefinition
  published?: ProcessDefinition
  draftIssues: ProcessIssue[]
}

export interface ProcessDesignerMetadata {
  format: number
  stepTypes: ProcessStepType[]
  statuses: string[]
  finalStatuses: string[]
  facts: Array<{ code: string; kind: 'Number' | 'Text' | 'Any'; name: L; operators: ConditionOperator[] }>
  outcomeStyles: OutcomeStyle[]
  requiredLanguages: string[]
  maxSteps: number
  maxOutcomes: number
}

/* ------------------------------------------------------------------ Registry (organisations, licences, registrations) */

export type EntityStatus = 'PendingVerification' | 'Active' | 'Suspended' | 'Closed'
export type RegistryItemStatus = 'Active' | 'Suspended' | 'Expired' | 'Revoked' | 'Cancelled'
export type HolderKind = 'Person' | 'Entity'
export type RegistryItemAction = 'Issued' | 'Renewed' | 'Amended' | 'Suspended' | 'Resumed' | 'Revoked' | 'Cancelled' | 'Expired'

/** An identifying field of an entity type; together the fields are unique within the type. */
export interface EntityIdentifier {
  key: string
  label: L
  pattern?: string | null
  upperCase: boolean
}

/** A role a representative can have for entities of a type. */
export interface EntityRole {
  code: string
  name: L
  isOwner: boolean
  canManageOthers: boolean
  /** A registrant may choose this role when registering an entity (the owner role always can). */
  canSelfRegister?: boolean
  /** Longest authorisation for this role in months (authorisation letter validity); null = no end required. */
  maxAuthorizationMonths?: number | null
}

/** A kind of entity (organisation, establishment, association, family file…), defined in the back office. */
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
  /** Code of the hidden service citizens register this type through (reviewed by its workflow); null = direct registration. */
  registrationServiceCode?: string | null
  /** Connector that looks entities of this type up in an external system (pre-fills the form); null = no lookup. */
  lookupConnectorCode?: string | null
}

/** Result of looking an entity up in the external system its type is connected to. */
export interface EntityLookupResult {
  /** False when the external system could not be reached. */
  available: boolean
  found: boolean
  name?: L | null
  profile?: Record<string, unknown> | null
  message?: string | null
}

/** Application data of an entity registration (sent to the type's hidden registration service). */
export interface EntityRegistrationData {
  entity: { typeCode: string; identifiers: Record<string, string>; name: L; profile: Record<string, unknown> }
  /** allowedCategories: service categories (catalogue topic slugs) the registrant may apply in; empty = all. */
  representative: { roleCode: string; validUntil?: string | null; allowedCategories: string[] }
  termsAccepted: boolean
}

export const isEntityRegistrationData = (data: unknown): data is EntityRegistrationData =>
  !!data && typeof data === 'object' && typeof (data as { entity?: unknown }).entity === 'object' && (data as { entity?: unknown }).entity !== null


export interface Representative {
  id: string
  /** UAE PASS account; null for someone added by Emirates ID who has not signed in yet. */
  userId?: string | null
  /** 784-YYYY-NNNNNNN-C; null for links made before Emirates IDs were recorded. */
  emiratesId?: string | null
  name: L
  roleCode: string
  roleName: L
  isMain: boolean
  canManageOthers: boolean
  /** Service categories (catalogue topic slugs) this person may apply in for the entity; empty = all categories. */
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
  /** The signed-in person's role, when they are an active representative. */
  myRoleCode?: string | null
  myRoleName?: L | null
  canManage: boolean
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
  canManage: boolean
  /** The signed-in person owns the entity (only the owner can transfer it). */
  isOwner?: boolean
  createdAt: string
  updatedAt: string
  updatedBy: string
}

export interface EntityInput {
  typeCode: string
  identifiers: Record<string, string>
  name: L
  profile?: Record<string, unknown>
}

export interface EntityProfileInput {
  name: L
  profile?: Record<string, unknown>
}

/** Hands the entity to a new owner, found by Emirates ID. */
export interface TransferOwnershipInput {
  emiratesId: string
  name?: L
  /** Role the current owner keeps; null = they leave the entity. */
  previousOwnerRole?: string | null
}

export interface RepresentativeInput {
  /** 784-YYYY-NNNNNNN-C */
  emiratesId: string
  name: L
  roleCode: string
  canManageOthers: boolean
  /** Service categories (catalogue topic slugs); empty or missing = all categories. */
  allowedCategories?: string[]
  validUntil?: string
}

export interface ActingAs {
  allowed: boolean
  entityId: string
  typeCode: string
  version: number
  name: L
  reason?: string | null
}

export interface ApplicantContext {
  allowed: boolean
  reason?: string | null
  entityId?: string | null
  entityTypeCode?: string | null
  entityVersion?: number | null
  entityName?: L | null
  itemId?: string | null
  itemNumber?: string | null
  itemTypeCode?: string | null
}

export interface ItemHolder {
  kind: HolderKind
  id: string
  name: L
  entityVersion?: number | null
  entityTypeCode?: string | null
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
  /** Code the holder shares so others can check the record on the public verify page. */
  verificationCode?: string | null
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

export interface RegistryItem extends RegistryItemSummary {
  data: Record<string, unknown>
  sourceApplicationId?: string | null
  history: RegistryItemEvent[]
  children: RegistryItemSummary[]
}

/** A reference list as listed publicly (GET /api/reference/lists). */
export interface ReferenceListSummary {
  code: string
  name: L
  description?: L | null
  parentListCode?: string | null
  itemCount: number
  version: number
}

/* Certificates (Documents module) */
export type PageOrientation = 'Portrait' | 'Landscape'
export type CertificateStatus = 'Valid' | 'Suspended' | 'Expired' | 'Revoked' | 'Superseded'

/** A certificate layout: self-contained HTML with {{placeholders}} (see docs/api-contract.md). */
export interface CertificateTemplate {
  code: string
  name: L
  html: string
  orientation: PageOrientation
  version: number
  isActive: boolean
  updatedAt: string
  updatedBy: string
}

export interface CertificateTemplateInput {
  name: L
  html: string
  orientation: PageOrientation
}

export interface Certificate {
  id: string
  number: string
  title: L
  holderName: L
  templateCode: string
  templateVersion: number
  applicationId?: string | null
  registryItemId?: string | null
  issuedAt: string
  expiresAt?: string | null
  status: CertificateStatus
  statusReason?: string | null
  statusChangedAt?: string | null
  verificationCode: string
}

/** What the public verification page shows. */
/** What the public verify page shows for a record (licence, branch…) checked by its verification code. */
export interface RecordVerification {
  number: string
  typeName: L
  holderName: L
  issuedAt: string
  expiresAt?: string | null
  status: RegistryItemStatus
  /** When it reached its current status (absent while active). */
  statusSince?: string | null
  /** The record it belongs to (e.g. a branch's licence). */
  parentNumber?: string | null
}

export interface CertificateVerification {
  number: string
  title: L
  holderName: L
  issuedAt: string
  expiresAt?: string | null
  status: CertificateStatus
  statusChangedAt?: string | null
}

// ---- back office polish ----
/** Inbox tab counts and the officer's SLA tiles (GET /workflow/tasks/counts). `all` is null without tasks.reassign. */
export interface TaskCounts {
  mine: number
  available: number
  all: number | null
  overdue: number
  dueToday: number
}

/** A queue with its display name, team leaders and workload (GET /workflow/queues). */
export interface QueueOverview {
  queue: string
  name?: L | null
  leaders: QueueLeader[]
  open?: number
  unassigned?: number
  overdue?: number
  updatedAt?: string | null
  updatedBy?: string | null
}

/** A process that uses a connection or a certificate layout (GET /workflow/processes/usages). */
export interface ProcessUsage {
  processId: string
  name: L
  isActive: boolean
  hasDraft: boolean
  connectors?: string[]
  certificateTemplates?: string[]
}
// ---- end back office polish ----

/* Audit log (GET /api/access/audit) */
export type AuditActorKind = 'staff' | 'citizen' | 'system' | 'unknown'

export interface AuditActor {
  kind: AuditActorKind
  id?: string | null
  /** Name per language, as the identity provider gave it. */
  name?: Record<string, string> | null
}

/** One saved change on the platform (one transaction in one module). */
export interface AuditEntry {
  id: string
  at: string
  module: string
  /** "{module}.{use-case}", e.g. "workflow.complete-task"; null when no command made the change. */
  action?: string | null
  actor: AuditActor
  clientAddress?: string | null
  changeCount: number
  /** "Entity:key" of the first changed records. */
  subjects: string[]
}

export interface AuditField {
  name: string
  old?: string | null
  new?: string | null
}

export interface AuditChange {
  entity: string
  key?: string | null
  operation: 'Added' | 'Modified' | 'Deleted'
  fields: AuditField[]
}

export interface AuditEntryDetail extends Omit<AuditEntry, 'changeCount' | 'subjects'> {
  traceId?: string | null
  changes: AuditChange[]
}

/** How long the audit log keeps entries: years in the log, then years in the archive (null = for good). Applied daily. */
export interface AuditRetention {
  keepYears: number
  archiveYears: number | null
  updatedAt: string
  updatedBy: string
  lastRun?: AuditRetentionRun | null
  counts: { live: number; archived: number; oldestLiveAt?: string | null; oldestArchivedAt?: string | null }
}

export interface AuditRetentionRun {
  ranAt: string
  archived: number
  deleted: number
}
