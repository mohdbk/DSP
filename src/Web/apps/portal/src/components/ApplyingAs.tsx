import { AegovCallout, AegovFormField, AegovLabel, AegovLink, AegovRadio, AegovRadioGroup, AegovSelect, AegovSelectOption } from '@aegov/designsystem-react'
import { registryApi, useAsync, useLocale, type ServiceDocument, localePath } from '@dsp/shared'
import { allEntities, allRecords } from '../lib/accountLists'
import { BuildingsIcon, Panel } from '@dsp/ui'
import { useEffect, useMemo } from 'react'

export interface ApplyingAsValue {
  /** Entity applied for ('' = the citizen themselves); sent as the application's `organizationId`. */
  organizationId: string
  /** '' = not about an existing item. */
  itemId: string
  /** Why the current choice cannot be submitted (not authorised, organisation inactive, item required). */
  blockedReason?: string
}

const ME = '__me'
const NONE = '__none'

/**
 * Who the application is for: the citizen, or an entity they represent (organisation, establishment… — checked with the
 * Registry for this service), and optionally which existing record it is about. Hidden when the citizen represents no
 * entity and holds nothing relevant, so the plain journey stays unchanged.
 */
export function ApplyingAs({ doc, value, onChange, disabled }: { doc: ServiceDocument; value: ApplyingAsValue; onChange: (v: ApplyingAsValue) => void; disabled?: boolean }) {
  const { t, l, formatDate } = useLocale()
  const registry = doc.application.registry
  // Registry problems must never block applying for oneself: treat a failed lookup as "nothing to choose".
  const orgs = useAsync((signal) => allEntities(signal).catch(() => []), 'apply:orgs')
  const items = useAsync((signal) => allRecords(signal).catch(() => []), 'apply:items')
  const canAct = useAsync(
    (signal) => (value.organizationId ? registryApi.canAct(value.organizationId, doc.code, signal) : Promise.resolve(undefined)),
    `apply:can-act:${value.organizationId}:${doc.code}`,
  )

  const actingOrgs = (orgs.data ?? []).filter((o) => o.myRoleCode)
  const itemType = registry?.itemType
  const holderItems = useMemo(
    () =>
      (items.data ?? []).filter(
        (i) =>
          (value.organizationId ? i.holder.kind === 'Entity' && i.holder.id === value.organizationId : i.holder.kind === 'Person') &&
          (!itemType || i.typeCode === itemType) &&
          (i.status === 'Active' || i.status === 'Suspended' || i.status === 'Expired'),
      ),
    [items.data, value.organizationId, itemType],
  )
  const showItems = !!itemType || holderItems.length > 0

  const blockedReason =
    value.organizationId && canAct.data && !canAct.data.allowed
      ? (canAct.data.reason ?? t('entitiesX.notAllowed'))
      : registry?.itemRequired && !value.itemId
        ? t('registryX.recordRequired')
        : undefined

  useEffect(() => {
    if (blockedReason !== value.blockedReason) onChange({ ...value, blockedReason })
  }, [blockedReason, value, onChange])

  if (!orgs.data || !items.data || (actingOrgs.length === 0 && !showItems)) return null

  return (
    <Panel title={t('registryX.applyingAsTitle')} id="applying-as-title" icon={BuildingsIcon}>
      <div className="flex flex-col gap-5">
        {actingOrgs.length > 0 && (
          <AegovRadioGroup
            name="applying-as"
            label={t('registryX.applyingAsLabel')}
            isDisabled={disabled}
            onAegovRadioGroupChange={(e) => {
              const v = String(e.detail.value ?? ME)
              onChange({ organizationId: v === ME ? '' : v, itemId: '' })
            }}
          >
            <AegovRadio value={ME} label={t('registryX.applyingAsMe')} isChecked={!value.organizationId} />
            {actingOrgs.map((o) => (
              <AegovRadio key={o.id} value={o.id} label={`${l(o.name)} · ${l(o.typeName)} (${Object.values(o.identifiers).join(' · ')})`} isChecked={value.organizationId === o.id} />
            ))}
          </AegovRadioGroup>
        )}

        {value.organizationId && canAct.data && !canAct.data.allowed && (
          <AegovCallout variant="warning" className="block">
            <p className="font-semibold">{t('entitiesX.notAllowedTitle')}</p>
            <p>{canAct.data.reason ?? t('entitiesX.notAllowed')}</p>
          </AegovCallout>
        )}

        {showItems && (
          <AegovFormField fieldId="applying-item">
            <AegovLabel htmlFor="applying-item">
              {registry?.itemRequired ? t('registryX.aboutRecordRequired') : t('registryX.aboutRecordOptional')}
            </AegovLabel>
            <AegovSelect
              appearance="listbox"
              isSearchable={holderItems.length > 8}
              fieldId="applying-item"
              value={value.itemId || NONE}
              isDisabled={disabled}
              onAegovSelectChange={(e) => {
                const v = String(e.detail.value ?? NONE)
                onChange({ ...value, itemId: v === NONE ? '' : v })
              }}
            >
              <AegovSelectOption value={NONE}>{t('registryX.notAboutRecord')}</AegovSelectOption>
              {holderItems.map((i) => (
                <AegovSelectOption key={i.id} value={i.id}>
                  {`${l(i.typeName)} · ${i.number}${i.expiresAt ? ` · ${t('registryX.expiresOn', { date: formatDate(i.expiresAt) })}` : ''}`}
                </AegovSelectOption>
              ))}
            </AegovSelect>
          </AegovFormField>
        )}
        {showItems && holderItems.length === 0 && (
          <p className="text-sm text-aeblack-500">
            {t('registryX.noMatchingRecords')} <AegovLink href={localePath('/licences')}>{t('registryX.recordsTitle')}</AegovLink>
          </p>
        )}
      </div>
    </Panel>
  )
}
