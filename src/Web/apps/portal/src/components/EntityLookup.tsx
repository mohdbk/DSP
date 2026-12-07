import { AegovButton, AegovCallout } from '@aegov/designsystem-react'
import { ProblemAlert, registryApi, useLocale, type EntityLookupResult, type EntityType } from '@dsp/shared'
import { SearchIcon, Surface } from '@dsp/ui'
import { useState } from 'react'

/**
 * "Look up" for entity types connected to an external system (e.g. the licensing system): fills the form from the
 * identifiers already entered. Never blocks registration — when nothing is found or the system is unavailable, the
 * citizen fills in the details themselves.
 */
export function EntityLookup({
  type,
  identifiers,
  disabled,
  onFound,
}: {
  type: EntityType
  identifiers: Record<string, string> | undefined
  disabled?: boolean
  onFound: (result: EntityLookupResult) => void
}) {
  const { t } = useLocale()
  const [busy, setBusy] = useState(false)
  const [result, setResult] = useState<EntityLookupResult>()
  const [error, setError] = useState<unknown>()
  if (!type.lookupConnectorCode) return null

  const complete = type.identifiers.every((f) => (identifiers?.[f.key] ?? '').trim().length > 0)

  const run = async () => {
    setBusy(true)
    setError(undefined)
    setResult(undefined)
    try {
      const found = await registryApi.lookup(type.code, identifiers ?? {})
      setResult(found)
      if (found.found) onFound(found)
    } catch (err) {
      setError(err)
    } finally {
      setBusy(false)
    }
  }

  return (
    <Surface className="flex flex-col gap-3">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <p className="text-sm text-aeblack-600">{t('entityLookupX.hint')}</p>
        <AegovButton appearance="outline" variant="primary" size="sm" isLoading={busy} isDisabled={disabled || !complete} onAegovButtonClick={() => void run()}>
          <SearchIcon className="size-4" />
          {t('entityLookupX.button')}
        </AegovButton>
      </div>
      {!complete && <p className="text-xs text-aeblack-500">{t('entityLookupX.needIdentifiers')}</p>}
      <ProblemAlert error={error} />
      {result?.found && (
        <AegovCallout variant="success" className="block" role="status">
          {t('entityLookupX.found')}
        </AegovCallout>
      )}
      {result && !result.found && (
        <AegovCallout variant={result.available ? 'info' : 'warning'} className="block" role="status">
          {result.available ? t('entityLookupX.notFound') : t('entityLookupX.unavailable')}
        </AegovCallout>
      )}
    </Surface>
  )
}
