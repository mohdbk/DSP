import {
  AegovButton,
  AegovCheckbox,
  AegovCheckboxGroup,
  AegovDatepicker,
  AegovFileupload,
  AegovFormField,
  AegovInput,
  AegovLabel,
  AegovRadio,
  AegovRadioGroup,
  AegovRange,
  AegovSelect,
  AegovSelectOption,
  AegovTextarea,
} from '@aegov/designsystem-react'
import { asNumber, enumOptionsIndexForValue, enumOptionsValueForIndex, getInputProps, type BaseInputTemplateProps, type WidgetProps } from '@rjsf/utils'
import { useState, type ReactNode } from 'react'
import { CalendarIcon } from '../icons'
import { useUiStrings } from '../strings'

/* All widgets render AEGOV form components: label via aegov-label inside aegov-form-field,
   errors via isInvalid + errorMessage, help via hint. */

type AegovInputType = 'date' | 'datetime-local' | 'email' | 'month' | 'number' | 'password' | 'search' | 'tel' | 'text' | 'time' | 'url' | 'week'

function errorOf(rawErrors: string[] | undefined, hideError?: boolean): string {
  if (hideError || !rawErrors?.length) return ''
  return [...new Set(rawErrors)].join(' ')
}

function hintOf(p: Pick<WidgetProps, 'options' | 'schema'>): string {
  const d = (p.options.description as string | undefined) ?? p.schema.description
  return typeof d === 'string' ? d : ''
}

/** Label with the AEGOV "(optional)" convention instead of starring required fields. */
function FieldLabel({ id, label, required, hide }: { id: string; label: string; required?: boolean; hide?: boolean }) {
  const t = useUiStrings()
  if (hide || !label) return null
  return (
    <AegovLabel htmlFor={id}>
      {label}
      {!required && <span className="ms-1 font-normal text-aeblack-500">{t('optional')}</span>}
    </AegovLabel>
  )
}

function Field({ p, children }: { p: WidgetProps; children: ReactNode }) {
  const error = errorOf(p.rawErrors, p.hideError)
  return (
    <AegovFormField fieldId={p.id} isInvalid={!!error} errorMessage={error} hint={hintOf(p)}>
      <FieldLabel id={p.id} label={p.label} required={p.required} hide={p.hideLabel} />
      {children}
    </AegovFormField>
  )
}

/** text, email, tel, url, password, number (UpDown), time, datetime-local, color (as text). */
export function BaseInputTemplate(p: BaseInputTemplateProps) {
  const { id, value, onChange, onBlur, onFocus, options, schema, required, disabled, readonly, placeholder, type } = p
  const inputProps = getInputProps(schema, type, options)
  const isNumber = inputProps.type === 'number' || inputProps.type === 'integer'
  const supported: AegovInputType[] = ['date', 'datetime-local', 'email', 'month', 'number', 'password', 'search', 'tel', 'text', 'time', 'url', 'week']
  const htmlType = (isNumber ? 'number' : supported.includes(inputProps.type as AegovInputType) ? inputProps.type : 'text') as AegovInputType
  const ltr = isNumber || ['tel', 'email', 'url', 'number'].includes(htmlType)
  const update = (v: string) => onChange(v === '' ? options.emptyValue : isNumber ? (asNumber(v) ?? v) : v)
  return (
    <Field p={p}>
      <AegovInput
        fieldId={id}
        name={p.htmlName ?? id}
        type={htmlType}
        value={value === undefined || value === null ? '' : String(value)}
        placeholder={placeholder || (inputProps.type === 'color' ? '#RRGGBB' : undefined)}
        isRequired={required}
        isDisabled={disabled}
        isReadonly={readonly}
        dir={ltr ? 'ltr' : undefined}
        // Every keystroke reaches the form (not only on blur/enter), so nothing typed is lost when the page re-renders,
        // e.g. on a language switch.
        onAegovInputValue={(e) => update(e.detail.value)}
        onAegovInputChange={(e) => update(e.detail.value)}
        onAegovInputBlur={() => onBlur(id, value)}
        onAegovInputFocus={() => onFocus(id, value)}
      />
    </Field>
  )
}

export function TextareaWidget(p: WidgetProps) {
  const { id, value, onChange, onBlur, onFocus, options, required, disabled, readonly, placeholder } = p
  return (
    <Field p={p}>
      <AegovTextarea
        fieldId={id}
        name={p.htmlName ?? id}
        value={value ?? ''}
        placeholder={placeholder || undefined}
        isRequired={required}
        isDisabled={disabled}
        isReadonly={readonly}
        onAegovTextareaValue={(e) => onChange(e.detail.value === '' ? options.emptyValue : e.detail.value)}
        onAegovTextareaChange={(e) => onChange(e.detail.value === '' ? options.emptyValue : e.detail.value)}
        onAegovTextareaBlur={() => onBlur(id, value)}
        onAegovTextareaFocus={() => onFocus(id, value)}
      />
    </Field>
  )
}

export function SelectWidget(p: WidgetProps) {
  const { id, value, onChange, options, required, disabled, readonly, placeholder, multiple } = p
  const enumOptions = options.enumOptions ?? []
  const index = enumOptionsIndexForValue(value, enumOptions, !!multiple)
  const current = Array.isArray(index) ? index.join(',') : index === undefined ? '' : String(index)
  const t = useUiStrings()
  return (
    <Field p={p}>
      {/* Always show a placeholder: without one the select displays its first option while the value is still empty. */}
      <AegovSelect
        appearance="listbox"
        isSearchable={enumOptions.length > 8}
        fieldId={id}
        name={p.htmlName ?? id}
        value={current}
        placeholder={placeholder || t('selectPlaceholder')}
        isMultiple={!!multiple}
        isRequired={required}
        isDisabled={disabled || readonly}
        onAegovSelectChange={(e) => {
          const v = e.detail.value
          if (Array.isArray(v)) onChange(v.map((i) => enumOptionsValueForIndex(i, enumOptions)))
          else onChange(v === '' ? options.emptyValue : enumOptionsValueForIndex(v, enumOptions, options.emptyValue))
        }}
      >
        {enumOptions.map((o, i) => (
          <AegovSelectOption key={i} value={String(i)} isDisabled={Array.isArray(options.enumDisabled) && options.enumDisabled.includes(o.value)}>
            {o.label}
          </AegovSelectOption>
        ))}
      </AegovSelect>
    </Field>
  )
}

export function RadioWidget(p: WidgetProps) {
  const { id, value, onChange, options, required, disabled, readonly, label, hideLabel } = p
  const t = useUiStrings()
  const enumOptions = options.enumOptions ?? []
  const index = enumOptionsIndexForValue(value, enumOptions, false)
  const error = errorOf(p.rawErrors, p.hideError)
  return (
    <AegovRadioGroup
      name={p.htmlName ?? id}
      label={hideLabel ? undefined : `${label}${required ? '' : ` ${t('optional')}`}`}
      hint={hintOf(p)}
      aria-required={required ? 'true' : undefined}
      isDisabled={disabled || readonly}
      isInvalid={!!error}
      errorMessage={error}
      orientation={options.inline ? 'horizontal' : 'vertical'}
      onAegovRadioGroupChange={(e) => onChange(enumOptionsValueForIndex(e.detail.value ?? '', enumOptions, options.emptyValue))}
    >
      {enumOptions.map((o, i) => (
        <AegovRadio key={i} value={String(i)} label={o.label} isChecked={String(index) === String(i)} />
      ))}
    </AegovRadioGroup>
  )
}

/** Boolean checkbox (label beside the box). */
export function CheckboxWidget(p: WidgetProps) {
  const { id, value, onChange, required, disabled, readonly, label } = p
  const error = errorOf(p.rawErrors, p.hideError)
  return (
    <AegovCheckbox
      fieldId={id}
      name={p.htmlName ?? id}
      label={label}
      hint={hintOf(p)}
      isChecked={!!value}
      aria-required={required ? 'true' : undefined}
      isDisabled={disabled || readonly}
      isInvalid={!!error}
      errorMessage={error}
      onAegovCheckboxChange={(e) => onChange(e.detail.checked)}
    />
  )
}

/** Array of enum values as a checkbox group. */
export function CheckboxesWidget(p: WidgetProps) {
  const { id, value, onChange, options, required, disabled, readonly, label, hideLabel } = p
  const t = useUiStrings()
  const enumOptions = options.enumOptions ?? []
  const selected: unknown[] = Array.isArray(value) ? value : []
  const error = errorOf(p.rawErrors, p.hideError)
  return (
    <AegovCheckboxGroup
      label={hideLabel ? undefined : `${label}${required ? '' : ` ${t('optional')}`}`}
      hint={hintOf(p)}
      aria-required={required ? 'true' : undefined}
      isDisabled={disabled || readonly}
      isInvalid={!!error}
      errorMessage={error}
      orientation={options.inline ? 'horizontal' : 'vertical'}
      onAegovCheckboxGroupChange={(e) => onChange(e.detail.values.map((i) => enumOptionsValueForIndex(i, enumOptions)))}
    >
      {enumOptions.map((o, i) => (
        <AegovCheckbox key={i} fieldId={`${id}-${i}`} value={String(i)} label={o.label} isChecked={selected.includes(o.value)} />
      ))}
    </AegovCheckboxGroup>
  )
}

/** "27/03/2007", "27-3-2007", "٢٧/٠٣/٢٠٠٧" → "2007-03-27" (UAE day-month-year order); undefined when not a real date. */
export function parseDayMonthYear(text: string): string | undefined {
  const latin = text.replace(/[٠-٩]/g, (d) => String(d.charCodeAt(0) - 0x0660)).replace(/[۰-۹]/g, (d) => String(d.charCodeAt(0) - 0x06f0))
  const m = /^\s*(\d{1,2})\s*[/.\-\s]\s*(\d{1,2})\s*[/.\-\s]\s*(\d{4})\s*$/.exec(latin)
  if (!m) return undefined
  const [day, month, year] = [Number(m[1]), Number(m[2]), Number(m[3])]
  const d = new Date(Date.UTC(year, month - 1, day))
  if (d.getUTCFullYear() !== year || d.getUTCMonth() !== month - 1 || d.getUTCDate() !== day) return undefined
  return `${year}-${String(month).padStart(2, '0')}-${String(day).padStart(2, '0')}`
}

function isoToDayMonthYear(value: unknown): string {
  if (typeof value !== 'string') return ''
  const m = /^(\d{4})-(\d{2})-(\d{2})$/.exec(value)
  return m ? `${m[3]}/${m[2]}/${m[1]}` : value
}

/**
 * format "date": typed DD/MM/YYYY entry (AEGOV date pattern: UAE day-month-year order; the AEGOV date picker's
 * own input is read-only, so it can't be typed into) plus the AEGOV date picker opened from a calendar button
 * (its documented `trigger` slot). RJSF always receives ISO YYYY-MM-DD; an unparseable entry is passed through
 * as typed so the schema's `format: date` check reports it.
 */
export function DateWidget(p: WidgetProps) {
  const { id, value, onChange, onBlur, onFocus, options, required, disabled, readonly, placeholder } = p
  const t = useUiStrings()
  const [text, setText] = useState(() => isoToDayMonthYear(value))
  // Follow value changes made elsewhere (calendar, reset, server data): adjust during render.
  const [seen, setSeen] = useState(value)
  if (value !== seen) {
    setSeen(value)
    if ((parseDayMonthYear(text) ?? (text || undefined)) !== value) setText(isoToDayMonthYear(value))
  }
  const error = errorOf(p.rawErrors, p.hideError)
  const iso = typeof value === 'string' && /^\d{4}-\d{2}-\d{2}$/.test(value) ? value : ''
  const commit = (v: string) => {
    setText(v)
    onChange(v.trim() === '' ? options.emptyValue : (parseDayMonthYear(v) ?? v))
  }
  return (
    <AegovFormField fieldId={id} isInvalid={!!error} errorMessage={error} hint={hintOf(p) || t('dateHint')}>
      <FieldLabel id={id} label={p.label} required={required} hide={p.hideLabel} />
      <div className="flex items-start gap-2">
        <AegovInput
          fieldId={id}
          name={p.htmlName ?? id}
          type="text"
          dir="ltr"
          className="min-w-0 flex-1"
          value={text}
          placeholder={placeholder || t('dateFormat')}
          isRequired={required}
          isDisabled={disabled}
          isReadonly={readonly}
          onAegovInputChange={(e) => commit(e.detail.value)}
          onAegovInputBlur={() => onBlur(id, value)}
          onAegovInputFocus={() => onFocus(id, value)}
        />
        {!readonly && (
          <AegovDatepicker
            value={iso}
            format="YYYY-MM-DD"
            isClearable={false}
            isDisabled={disabled}
            onAegovDatepickerChange={(e) => {
              const v = e.detail.value
              if (!v) return
              setText(isoToDayMonthYear(v))
              onChange(v)
            }}
          >
            <AegovButton slot="trigger" appearance="outline" variant="neutral-max" isIcon isDisabled={disabled} aria-label={t('chooseDate')}>
              <CalendarIcon className="size-5" />
            </AegovButton>
          </AegovDatepicker>
        )}
      </div>
    </AegovFormField>
  )
}

/** format "date-time" / "time" (and AltDateTimeWidget): native-typed AEGOV inputs. */
export function DateTimeWidget(p: WidgetProps) {
  return <BaseInputTemplate {...(p as BaseInputTemplateProps)} type="datetime-local" />
}
export function TimeWidget(p: WidgetProps) {
  return <BaseInputTemplate {...(p as BaseInputTemplateProps)} type="time" />
}

export function RangeWidget(p: WidgetProps) {
  const { id, value, onChange, required, disabled, readonly, label, schema } = p
  const error = errorOf(p.rawErrors, p.hideError)
  return (
    <AegovRange
      fieldId={id}
      name={p.htmlName ?? id}
      label={label}
      hint={hintOf(p)}
      min={typeof schema.minimum === 'number' ? schema.minimum : 0}
      max={typeof schema.maximum === 'number' ? schema.maximum : 100}
      step={typeof schema.multipleOf === 'number' ? schema.multipleOf : 1}
      value={typeof value === 'number' ? value : undefined}
      display="tooltip"
      isRequired={required}
      isDisabled={disabled || readonly}
      isInvalid={!!error}
      errorMessage={error}
      onAegovRangeChange={(e) => onChange(e.detail.value)}
    />
  )
}

/** File placeholder: the File is kept in formContext.files[fieldId]; the field value becomes the file name. */
export function FileWidget(p: WidgetProps) {
  const { id, onChange, options, required, disabled, readonly, label, registry } = p
  const files = (registry.formContext as { files?: Record<string, File> } | undefined)?.files ?? {}
  const error = errorOf(p.rawErrors, p.hideError)
  return (
    <AegovFileupload
      fieldId={id}
      name={p.htmlName ?? id}
      label={label}
      hint={hintOf(p)}
      accept={typeof options.accept === 'string' ? options.accept : undefined}
      maxFileSize={typeof options.maxSize === 'number' ? options.maxSize : undefined}
      isRequired={required}
      isDisabled={disabled || readonly}
      isInvalid={!!error}
      errorMessage={error}
      onAegovFileuploadChange={(e) => {
        const f = e.detail.files[0]
        if (f) files[id] = f
        else delete files[id]
        onChange(f ? f.name : options.emptyValue)
      }}
      onAegovFileuploadRemove={(e) => {
        if (!e.detail.remaining.length) {
          delete files[id]
          onChange(options.emptyValue)
        }
      }}
    />
  )
}

/** AEGOV "Emirates ID input" pattern: 784-YYYY-NNNNNNN-C, numeric keypad, LTR, auto-formatted. ui:widget "emiratesId". */
export function EmiratesIdWidget(p: WidgetProps) {
  const { id, value, onChange, onBlur, options, required, disabled, readonly } = p
  const format = (raw: string) => {
    const d = raw.replace(/\D/g, '').slice(0, 15)
    return [d.slice(0, 3), d.slice(3, 7), d.slice(7, 14), d.slice(14, 15)].filter(Boolean).join('-')
  }
  return (
    <Field p={p}>
      <AegovInput
        fieldId={id}
        name={p.htmlName ?? id}
        value={typeof value === 'string' ? value : ''}
        placeholder="784-XXXX-XXXXXXX-X"
        inputMode="numeric"
        dir="ltr"
        isRequired={required}
        isDisabled={disabled}
        isReadonly={readonly}
        onAegovInputChange={(e) => {
          const v = format(e.detail.value)
          onChange(v === '' ? options.emptyValue : v)
        }}
        onAegovInputBlur={() => onBlur(id, value)}
      />
    </Field>
  )
}

/** AEGOV "Contact number" pattern: +971 country code shown before a national mobile number. ui:widget "contactNumber". */
export function ContactNumberWidget(p: WidgetProps) {
  const { id, value, onChange, onBlur, options, required, disabled, readonly } = p
  const national = typeof value === 'string' ? value.replace(/^\+971\s?/, '') : ''
  const [local, setLocal] = useState(national)
  return (
    <Field p={p}>
      <AegovInput
        fieldId={id}
        name={p.htmlName ?? id}
        type="tel"
        value={local}
        placeholder="5X XXX XXXX"
        dir="ltr"
        isRequired={required}
        isDisabled={disabled}
        isReadonly={readonly}
        onAegovInputChange={(e) => {
          const digits = e.detail.value.replace(/[^\d ]/g, '').replace(/^0/, '')
          setLocal(digits)
          onChange(digits.trim() ? `+971${digits.replace(/\s/g, '')}` : options.emptyValue)
        }}
        onAegovInputBlur={() => onBlur(id, value)}
      >
        <span slot="icon-start" className="text-sm font-semibold text-aeblack-600">
          +971
        </span>
      </AegovInput>
    </Field>
  )
}
