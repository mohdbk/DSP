import { useLocale, type L } from '@/shared'
import { WarningCircleIcon } from '@phosphor-icons/react'
import type { ReactNode } from 'react'
import { Checkbox } from '@/components/ui/checkbox'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { RadioGroup, RadioGroupItem } from '@/components/ui/radio-group'
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select'
import { Textarea } from '@/components/ui/textarea'
import { cn } from '@/lib/utils'

/* Labelled shadcn form controls used across the back office: visible label, "(optional)" marker,
   hint and error message (icon + text) wired with aria-describedby / aria-invalid. */

interface Base {
  id: string
  label: string
  hint?: string
  error?: string
  isRequired?: boolean
  /** Filters and search boxes are optional by nature: no "(optional)" marker. */
  isFilter?: boolean
  isDisabled?: boolean
  isReadonly?: boolean
  dir?: 'ltr' | 'rtl' | 'auto'
  lang?: string
  className?: string
}

/** Radix Select items cannot carry "", so the empty choice uses this sentinel. */
const EMPTY = '__empty__'

export function FieldShell({ id, label, hint, error, isRequired, isFilter, className, children, labelLang }: { id: string; label: string; hint?: string; error?: string; isRequired?: boolean; isFilter?: boolean; className?: string; children: ReactNode; labelLang?: string }) {
  const { t } = useLocale()
  return (
    <div className={cn('flex min-w-0 flex-col gap-2', className)}>
      <Label htmlFor={id} lang={labelLang}>
        {label}
        {!isRequired && !isFilter && <span className="font-normal text-muted-foreground">{t('common.optional')}</span>}
      </Label>
      {children}
      {hint && !error && (
        <p id={`${id}-hint`} className="text-xs text-muted-foreground">
          {hint}
        </p>
      )}
      {error && (
        <p id={`${id}-error`} className="flex items-center gap-1 text-xs font-medium text-destructive">
          <WarningCircleIcon className="size-4 shrink-0" aria-hidden="true" />
          {error}
        </p>
      )}
    </div>
  )
}

const describedBy = (id: string, hint?: string, error?: string) => (error ? `${id}-error` : hint ? `${id}-hint` : undefined)

/** `suggestions` offers values to pick from while still allowing any text (a native datalist). */
export function TextInput({ id, label, hint, error, isRequired, isFilter, isDisabled, isReadonly, dir, lang, value, onChange, onBlur, type = 'text', placeholder, className, suggestions }: Base & { value: string; onChange: (v: string) => void; onBlur?: () => void; type?: 'text' | 'email' | 'tel' | 'url' | 'number' | 'search' | 'datetime-local' | 'date' | 'time'; placeholder?: string; suggestions?: string[] }) {
  const listId = suggestions?.length ? `${id}-suggestions` : undefined
  return (
    <FieldShell id={id} label={label} hint={hint} error={error} isRequired={isRequired} isFilter={isFilter} className={className}>
      <Input
        id={id}
        type={type}
        value={value}
        placeholder={placeholder}
        aria-required={isRequired || undefined}
        disabled={isDisabled}
        readOnly={isReadonly}
        dir={dir}
        lang={lang}
        aria-invalid={!!error || undefined}
        aria-describedby={describedBy(id, hint, error)}
        className={cn(isReadonly && 'bg-muted')}
        list={listId}
        onChange={(e) => onChange(e.target.value)}
        onBlur={onBlur}
      />
      {listId && (
        <datalist id={listId}>
          {suggestions!.map((s) => (
            <option key={s} value={s} />
          ))}
        </datalist>
      )}
    </FieldShell>
  )
}

export function TextAreaInput({ id, label, hint, error, isRequired, isDisabled, isReadonly, dir, lang, value, onChange, onBlur, mono, rows, className }: Base & { value: string; onChange: (v: string) => void; onBlur?: () => void; mono?: boolean; rows?: number }) {
  return (
    <FieldShell id={id} label={label} hint={hint} error={error} isRequired={isRequired} className={className}>
      <Textarea
        id={id}
        value={value}
        aria-required={isRequired || undefined}
        disabled={isDisabled}
        readOnly={isReadonly}
        dir={dir}
        lang={lang}
        rows={rows}
        aria-invalid={!!error || undefined}
        aria-describedby={describedBy(id, hint, error)}
        className={cn(mono && 'font-mono text-xs leading-relaxed field-sizing-fixed max-h-[70svh] whitespace-pre [tab-size:2] overflow-auto', isReadonly && 'bg-muted')}
        onChange={(e) => onChange(e.target.value)}
        onBlur={onBlur}
      />
    </FieldShell>
  )
}

export function SelectInput({ id, label, hint, error, isRequired, isFilter, isDisabled, value, onChange, options, placeholder, className }: Base & { value: string; onChange: (v: string) => void; options: Array<{ value: string; label: string }>; placeholder?: string }) {
  return (
    <FieldShell id={id} label={label} hint={hint} error={error} isRequired={isRequired} isFilter={isFilter} className={className}>
      <Select value={value === '' ? (options.some((o) => o.value === '') ? EMPTY : '') : value} disabled={isDisabled} onValueChange={(v) => onChange(v === EMPTY ? '' : v)}>
        <SelectTrigger id={id} className="w-full" aria-invalid={!!error || undefined} aria-describedby={describedBy(id, hint, error)}>
          <SelectValue placeholder={placeholder} />
        </SelectTrigger>
        <SelectContent>
          {options.map((o) => (
            <SelectItem key={o.value || EMPTY} value={o.value || EMPTY}>
              {o.label}
            </SelectItem>
          ))}
        </SelectContent>
      </Select>
    </FieldShell>
  )
}

export function CheckboxInput({ id, label, checked, onChange, isDisabled, description }: { id: string; label: string; checked: boolean; onChange: (v: boolean) => void; isDisabled?: boolean; description?: string }) {
  return (
    <div className="flex items-start gap-2">
      <Checkbox id={id} checked={checked} disabled={isDisabled} onCheckedChange={(v) => onChange(v === true)} className="mt-0.5" />
      <div className="grid gap-1">
        <Label htmlFor={id} className="font-normal">
          {label}
        </Label>
        {description && <p className="text-xs text-muted-foreground">{description}</p>}
      </div>
    </div>
  )
}

/** Single choice as radio buttons (horizontal by default). */
export function RadioChoice<T extends string>({ id, label, value, onChange, options, orientation = 'horizontal' }: { id: string; label: string; value: T; onChange: (v: T) => void; options: Array<{ value: T; label: string }>; orientation?: 'horizontal' | 'vertical' }) {
  return (
    <fieldset className="flex flex-col gap-2">
      <legend className="mb-2 text-sm font-medium">{label}</legend>
      <RadioGroup value={value} onValueChange={(v) => onChange(v as T)} orientation={orientation} className={cn(orientation === 'horizontal' ? 'flex flex-wrap gap-x-6 gap-y-2' : 'grid gap-2')}>
        {options.map((o) => (
          <div key={o.value} className="flex items-center gap-2">
            <RadioGroupItem id={`${id}-${o.value}`} value={o.value} />
            <Label htmlFor={`${id}-${o.value}`} className="font-normal">
              {o.label}
            </Label>
          </div>
        ))}
      </RadioGroup>
    </fieldset>
  )
}

/**
 * Localised text editor: one input per enabled language (GET /api/localization/languages), each in
 * its own direction; languages in `required` are mandatory when the field is required.
 */
/** `error` is a problem with the value as a whole (e.g. from the server); `errors` are per language. */
export function LField({ id, label, hint, value, onChange, multiline, isRequired, showErrors, errors, error }: { id: string; label: string; hint?: string; value: L | undefined | null; onChange: (v: L) => void; multiline?: boolean; isRequired?: boolean; showErrors?: boolean; errors?: Record<string, string | undefined>; error?: string }) {
  const { t, languages, requiredLanguages } = useLocale()
  const v = value ?? {}
  return (
    <fieldset className="flex flex-col gap-2">
      <legend className="mb-2 text-sm font-medium">{label}</legend>
      {hint && <p className="-mt-1 mb-1 text-xs text-muted-foreground">{hint}</p>}
      <div className={cn('grid gap-3', languages.length > 1 && 'md:grid-cols-2')}>
        {languages.map((lang) => {
          const required = !!isRequired && requiredLanguages.includes(lang.code)
          const text = v[lang.code] ?? ''
          const props = {
            id: `${id}-${lang.code}`,
            label: lang.nativeName,
            dir: lang.dir,
            lang: lang.code,
            isRequired: required,
            value: text,
            error: errors?.[lang.code] ?? (showErrors && required && !text.trim() ? t('validation.required') : undefined),
            onChange: (next: string) => onChange({ ...v, [lang.code]: next }),
          }
          return multiline ? <TextAreaInput key={lang.code} {...props} rows={3} /> : <TextInput key={lang.code} {...props} />
        })}
      </div>
      {error && (
        <p id={`${id}-error`} className="flex items-center gap-1 text-xs font-medium text-destructive">
          <WarningCircleIcon className="size-4 shrink-0" aria-hidden="true" />
          {error}
        </p>
      )}
    </fieldset>
  )
}
