export * from './api/types'
export { ApiError, apiFetch, apiJson, configureApi, problemFieldErrors, problemToErrorSchema, type RequestOptions } from './api/client'
export { accessApi, localizationApi, applicationsApi, backofficeApi, catalogAdminApi, catalogApi, documentsApi, notificationsApi, paymentsApi, registryApi, referenceApi, tasksApi, queuesApi, connectorsApi, certificatesApi } from './api/endpoints'
// ---- portal polish ----
export { draftsApi, feedbackApi, fetchList, listLocally, type ApplicationDraft, type ApplicationDraftSummary, type PageFeedbackReason } from './api/endpoints'
// ---- end portal polish ----
export {
  CALLBACK_PATH,
  createUserManager,
  displayName,
  formatEmiratesId,
  getClaim,
  getClaimValues,
  maskEmiratesId,
  type OidcOptions,
  type SigninState,
} from './auth/oidc'
export { RequireAuth } from './auth/RequireAuth'
export { AuthCallback } from './auth/AuthCallback'
export { DspAuthProvider } from './auth/DspAuthProvider'
export { getCurrencyConfig, loadCurrencyConfig, setCurrencyConfig, useCurrencyConfig, type CurrencyConfig, type CurrencyInfo } from './i18n'
export { initI18n, preferredLanguage, FALLBACK_LANGUAGES, dirOf, getLanguageConfig, loadLanguageConfig, setLanguageConfig, useLanguageConfig, type LanguageConfig, type LanguageInfo } from './i18n'
export { useLocale, pickL } from './i18n/useLocale'
export { AppProviders } from './components/AppProviders'
export { LanguageSwitch } from './components/LanguageSwitch'
export { ProblemAlert } from './components/ProblemAlert'
export { StatusBadge, PaymentStatusBadge } from './components/StatusBadge'
export { useAsync, type AsyncState } from './lib/useAsync'
export { PageTitleProvider, formatPageTitle, usePageTitle, type PageTitleRoutes } from './lib/pageTitle'
export { useDebouncedValue } from './lib/useDebouncedValue'
// ---- server-side lists (back office DataTable + portal) ----
export {
  PAGE_SIZES,
  activeFilterCount,
  applyListPatch,
  emptyListQuery,
  fromSearchParams,
  listQuery,
  sortDirection,
  toListParams,
  toSearchParams,
  toggleSort,
  type FacetValue,
  type ListQuery,
  type ListQueryPatch,
  type ListRange,
  type ListResult,
} from './lib/listQuery'
export { useServerList, type ServerList, type ServerListOptions } from './lib/useServerList'
// ---- end server-side lists ----
export { formParts, humanizeKey, profileFieldTitle, profileProperties, profileValueText, schemaText } from './lib/profileSchema'
export { usePlaceholders } from './lib/usePlaceholders'
export { evaluateCondition, failedRules, failedRulesOf, ruleProblem, valueAt, type RuleProblem } from './lib/submissionRules'
export { AccessibilityButton, AccessibilitySettings } from './components/AccessibilityPanel'
export { initDisplaySettings, setDisplaySettings, useDisplaySettings, type DisplaySettings } from './lib/displaySettings'
export { StatusTimeline, DocumentsList, ApplicationDataView } from './components/ApplicationParts'
export { AppAuthProvider } from './auth/AppAuthProvider'
export { DevModeBadge } from './auth/DevModeBadge'
export { DevSignInPage, type DevPersona } from './auth/DevSignInPage'
export { useAuthMode } from './auth/authMode'
export { DEV_SIGN_IN_PATH, decodeJwtPayload, devSignIn, type AuthMode } from './auth/devAuthCore'
export { useAegovRouterLinks } from './routing/useAegovRouterLinks'
export { appPath, enablePathLanguage, isPathLanguageEnabled, isUnprefixed, languageWindow, localePath, splitLanguage } from './routing/pathLanguage'
export { Toaster } from './components/Toaster'
export { useToast, type ToastApi } from './components/toast'
