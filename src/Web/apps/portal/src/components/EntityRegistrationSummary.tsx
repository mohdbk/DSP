import { useAsync, useLocale, type EntityRegistrationData } from '@dsp/shared'
import { DescriptionList } from '@dsp/ui'
import { useServiceCategories } from '../lib/categories'
import { profileFieldTitle, profileValue } from '../lib/entityForms'
import { useResolvedType } from '../lib/useResolvedType'
import { allEntityTypes } from '../lib/accountLists'

/** Readable summary of an entity registration application's data (type, name, identifiers, profile, role). */
export function EntityRegistrationSummary({ data }: { data: EntityRegistrationData }) {
  const { t, l, lang, formatDate } = useLocale()
  const types = useAsync((signal) => allEntityTypes(signal), 'registry:entity-types')
  // Choice labels of reference-list fields (e.g. legal form) come from the back-office lists, in the current language.
  const type = useResolvedType(types.data?.find((x) => x.code === data.entity.typeCode), lang)
  const role = type?.roles.find((r) => r.code === data.representative?.roleCode)
  const { describe } = useServiceCategories()
  const categories = data.representative?.allowedCategories ?? (data.representative as { allowedServices?: string[] } | undefined)?.allowedServices
  const profile = Object.entries(data.entity.profile ?? {}).filter(([, v]) => v !== null && v !== undefined && v !== '')
  return (
    <DescriptionList
      columns={2}
      items={[
        { term: t('entityRegX.type'), value: type ? l(type.name) : data.entity.typeCode },
        { term: t('entityRegX.name'), value: l(data.entity.name) },
        ...Object.entries(data.entity.identifiers ?? {}).map(([key, value]) => ({
          term: type?.identifiers.find((i) => i.key === key)?.label ? l(type!.identifiers.find((i) => i.key === key)!.label) : key,
          value: <span dir="ltr">{value}</span>,
        })),
        ...profile.map(([key, value]) => ({
          term: profileFieldTitle(type, key, lang) ?? key,
          value: profileValue(type, key, value, lang, { yes: t('entityCatX.yes'), no: t('entityCatX.no') }),
        })),
        { term: t('entityRegX.role'), value: role ? l(role.name) : data.representative?.roleCode },
        ...(data.representative?.validUntil ? [{ term: t('entityRegX.validUntil'), value: formatDate(data.representative.validUntil) }] : []),
        { term: t('entityCatX.registrantCategories'), value: describe(categories) },
      ]}
    />
  )
}
