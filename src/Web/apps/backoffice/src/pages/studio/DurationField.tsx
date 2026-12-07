import { DURATION_UNITS, useLocale, type DurationUnit, type ProcessDuration } from '@/shared'
import { SelectInput, TextInput } from '@/components/fields'

/**
 * An amount + unit (hours, days, working hours, working days). Working units follow the working calendar managed in the
 * back office. With `optional`, an empty amount clears the value (null).
 */
export function DurationField({
  id,
  label,
  hint,
  value,
  onChange,
  error,
  optional,
  readOnly,
  defaultUnit = 'workingDays',
}: {
  id: string
  label: string
  hint?: string
  value: ProcessDuration | null | undefined
  onChange: (value: ProcessDuration | null) => void
  error?: string
  optional?: boolean
  readOnly?: boolean
  defaultUnit?: DurationUnit
}) {
  const { t } = useLocale()
  const unit = value?.unit ?? defaultUnit
  return (
    <div className="grid gap-3 sm:grid-cols-[minmax(0,1fr)_minmax(0,1.4fr)]">
      <TextInput
        id={`${id}-amount`}
        label={label}
        hint={hint}
        type="number"
        isRequired={!optional}
        value={value ? String(value.amount) : ''}
        onChange={(v) => {
          if (v.trim() === '') onChange(optional ? null : { amount: 0, unit })
          else onChange({ amount: Math.max(0, Math.round(Number(v))), unit })
        }}
        error={error}
        dir="ltr"
        isReadonly={readOnly}
      />
      <SelectInput
        id={`${id}-unit`}
        label={t('studio.durationUnitLabel')}
        value={unit}
        onChange={(u) => onChange({ amount: value?.amount ?? 1, unit: u as DurationUnit })}
        options={DURATION_UNITS.map((u) => ({ value: u, label: t(`studio.durationUnit.${u}`) }))}
        isDisabled={readOnly || (optional && !value)}
      />
    </div>
  )
}
