/*
 * Back-office entry to @dsp/shared. The package barrel also exports the portal's AEGOV components
 * (ProblemAlert, StatusBadge, DevSignInPage…), which would pull AEGOV and RJSF into every back-office
 * page. The back office only needs the framework-free parts, re-exported here from their modules so
 * AEGOV code ships only with the citizen-form preview. Types come from the barrel (erased at build).
 */
export type * from '@dsp/shared'
export { APPLICATION_STATUSES, AUDIENCES, DURATION_UNITS, FINAL_STATUSES, TIMED_OUT_PORT, representativeActions } from '../../../packages/shared/src/api/types'
export { ApiError, apiFetch, apiJson, problemFieldErrors } from '../../../packages/shared/src/api/client'
export { accessApi, backofficeApi, catalogAdminApi, catalogApi, documentsApi, localizationApi, paymentsApi, processesApi, referenceApi, tasksApi, queuesApi, connectorsApi, certificatesApi } from '../../../packages/shared/src/api/endpoints'
export { createUserManager, displayName, formatEmiratesId, getClaimValues } from '../../../packages/shared/src/auth/oidc'
export { AppAuthProvider } from '../../../packages/shared/src/auth/AppAuthProvider'
export { useAuthMode } from '../../../packages/shared/src/auth/authMode'
export { devSignIn } from '../../../packages/shared/src/auth/devAuthCore'
export { getCurrencyConfig, initI18n, loadCurrencyConfig, loadLanguageConfig, useCurrencyConfig, type CurrencyInfo } from '../../../packages/shared/src/i18n'
export { useLocale } from '../../../packages/shared/src/i18n/useLocale'
export { useAsync } from '../../../packages/shared/src/lib/useAsync'
export { useDebouncedValue } from '../../../packages/shared/src/lib/useDebouncedValue'
export { initDisplaySettings, useDisplaySettings } from '../../../packages/shared/src/lib/displaySettings'
export { formParts, humanizeKey, profileFieldTitle, profileProperties, profileValueText, schemaText } from '../../../packages/shared/src/lib/profileSchema'
// ---- server-side lists ----
export { PAGE_SIZES, activeFilterCount, applyListPatch, emptyListQuery, fromSearchParams, listQuery, sortDirection, toListParams, toSearchParams, toggleSort } from '../../../packages/shared/src/lib/listQuery'
export { useServerList } from '../../../packages/shared/src/lib/useServerList'
export { failedRules } from '../../../packages/shared/src/lib/submissionRules'
export { fetchAll, fetchList, listLocally, processUsagesApi, queueAdminApi, taskInboxApi } from '../../../packages/shared/src/api/endpoints'
