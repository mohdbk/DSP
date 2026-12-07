import { accessApi, useLocale, type StaffMember } from '@/shared'
import { ServerCombobox } from './ServerCombobox'

/**
 * Picks a colleague from the staff directory (people who have signed in to the back office, or were added by an
 * administrator). Searches name, email and user id on the server; hidden members are not offered. The value is the user
 * id tasks and role assignments use; `onChange` also gives the member, for their name.
 */
export function StaffPicker({
  id,
  label,
  hint,
  error,
  isRequired,
  isDisabled,
  value,
  onChange,
  allowClear,
  fallbackLabel,
  className,
}: {
  id: string
  label: string
  hint?: string
  error?: string
  isRequired?: boolean
  isDisabled?: boolean
  value: string | null | undefined
  onChange: (userId: string | null, member?: StaffMember) => void
  allowClear?: boolean
  /** Name saved with the value, shown when the person is not (or no longer) in the directory. */
  fallbackLabel?: string
  className?: string
}) {
  const { t, l } = useLocale()
  return (
    <ServerCombobox<StaffMember>
      id={id}
      label={label}
      hint={hint}
      error={error}
      isRequired={isRequired}
      isDisabled={isDisabled}
      value={value}
      onChange={onChange}
      fetcher={accessApi.staff}
      valueOf={(s) => s.userId}
      labelOf={(s) => l(s.name) || s.userId}
      detailOf={(s) => (s.email && s.email !== s.userId ? `${s.email} · ${s.userId}` : s.userId)}
      valueField="userId"
      filters={{ isActive: ['true'] }}
      sort={['name']}
      placeholder={t('staff.choose')}
      allowClear={allowClear}
      fallbackLabel={fallbackLabel}
      className={className}
    />
  )
}
