import { AegovButton, AegovCallout, AegovInput } from '@aegov/designsystem-react'
import {
  getSubmitButtonOptions,
  type ArrayFieldDescriptionProps,
  type ArrayFieldItemButtonsTemplateProps,
  type ArrayFieldItemTemplateProps,
  type ArrayFieldTemplateProps,
  type ArrayFieldTitleProps,
  type DescriptionFieldProps,
  type ErrorListProps,
  type FieldErrorProps,
  type FieldHelpProps,
  type FieldTemplateProps,
  type IconButtonProps,
  type MultiSchemaFieldTemplateProps,
  type ObjectFieldTemplateProps,
  type OptionalDataControlsTemplateProps,
  type SubmitButtonProps,
  type TitleFieldProps,
  type UnsupportedFieldProps,
  type WrapIfAdditionalTemplateProps,
} from '@rjsf/utils'
import { ArrowDownIcon, ArrowUpIcon, CloseIcon, ErrorIcon, PlusIcon, TrashIcon } from '../icons'
import { useUiStrings } from '../strings'

/* Layout templates and every RJSF button, rendered with AEGOV components (no RJSF default HTML). */

/** Display text for a primitive value in read-only (summary) mode: enum titles, dates, booleans. */
function readonlyText(value: unknown, schema: FieldTemplateProps['schema'], uiSchema: FieldTemplateProps['uiSchema'], t: ReturnType<typeof useUiStrings>): string | undefined {
  if (value === undefined || value === null || value === '') return undefined
  if (typeof value === 'boolean') return value ? t('yes') : t('no')
  const enumValues = (schema.enum ?? []) as unknown[]
  const enumNames = uiSchema?.['ui:enumNames'] as string[] | undefined
  const idx = enumValues.indexOf(value)
  if (idx >= 0 && enumNames?.[idx]) return enumNames[idx]
  const option = (schema.oneOf ?? schema.anyOf ?? []).find((o) => typeof o === 'object' && o.const === value)
  if (option && typeof option === 'object' && option.title) return option.title
  if (typeof value === 'string' && (schema.format === 'date' || schema.format === 'date-time')) {
    const d = new Date(value)
    if (!Number.isNaN(d.getTime())) {
      const lang = document.documentElement.lang || 'en'
      // Same pattern as the apps' formatDate: "11 November 2026" (language + UAE region, Latin digits).
      return new Intl.DateTimeFormat(`${lang}-AE`, { day: 'numeric', month: 'long', year: 'numeric', ...(schema.format === 'date-time' ? { hour: 'numeric', minute: '2-digit' } : {}), numberingSystem: 'latn' }).format(d)
    }
  }
  return String(value)
}

export function FieldTemplate({ children, hidden, classNames, rawHelp, id, readonly, schema, uiSchema, label, formData }: FieldTemplateProps) {
  const t = useUiStrings()
  if (hidden) return <div className="hidden">{children}</div>
  // Read-only forms (submitted application) render as a summary list, not as locked inputs.
  const primitive = schema.type !== 'object' && schema.type !== 'array' && schema.format !== 'data-url'
  if (readonly && primitive && id !== 'root') {
    const text = readonlyText(formData, schema, uiSchema, t)
    return (
      <div className={`flex min-w-0 flex-col gap-0.5 ${classNames ?? ''}`}>
        <span className="text-sm text-aeblack-500">{label}</span>
        <span className={text ? 'font-medium break-words text-aeblack-800' : 'text-aeblack-500'}>{text ?? t('notProvided')}</span>
      </div>
    )
  }
  return (
    <div className={`flex flex-col ${classNames ?? ''}`}>
      {children}
      {rawHelp && (
        <p id={`${id}__help`} className="mt-1.5 text-sm text-aeblack-500">
          {rawHelp}
        </p>
      )}
    </div>
  )
}

export function ObjectFieldTemplate({ title, description, properties, fieldPathId, uiSchema, readonly }: ObjectFieldTemplateProps) {
  const isRoot = fieldPathId.$id === 'root' || !fieldPathId.path?.length
  if (readonly) {
    // Summary layout: section heading + two-column label/value grid (no nested cards).
    const grid = (
      <div className="grid grid-cols-1 gap-x-8 gap-y-4 sm:grid-cols-2">
        {properties.map((p) => (
          <div key={p.name} className={p.hidden ? 'hidden' : undefined}>
            {p.content}
          </div>
        ))}
      </div>
    )
    if (isRoot) return <div className="flex flex-col gap-8">{properties.map((p) => <div key={p.name} className={p.hidden ? 'hidden' : undefined}>{p.content}</div>)}</div>
    return (
      <section id={fieldPathId.$id} className="sm:col-span-2">
        {title && <h3 className="mb-4 border-b border-aeblack-100 pb-2.5 text-lg font-semibold text-aeblack-800">{title}</h3>}
        {grid}
      </section>
    )
  }
  const content = (
    <div className="flex flex-col gap-6">
      {properties.map((p) => (
        <div key={p.name} className={p.hidden ? 'hidden' : undefined}>
          {p.content}
        </div>
      ))}
    </div>
  )
  if (isRoot && !uiSchema?.['ui:title']) return content
  return (
    <fieldset id={fieldPathId.$id} className={isRoot ? '' : 'rounded-xl border border-aeblack-100 bg-whitely-50 p-5 sm:p-6'}>
      {/* Floated legend renders inside the card (a plain legend straddles the fieldset's top edge). */}
      {title && <legend className="float-start mb-5 w-full border-b border-aeblack-100 pb-3 text-xl font-bold text-aeblack-800">{title}</legend>}
      <div className="clear-both">
        {description && <div className="mb-4 text-sm text-aeblack-600">{description}</div>}
        {content}
      </div>
    </fieldset>
  )
}

/**
 * A list without a configured title falls back to its property key ("siblings", "contactPersons"): show it as words
 * in sentence case rather than a raw key. Form authors should still set a bilingual ui:title.
 */
function listTitle(title: string | undefined) {
  if (!title || !/^[a-z][A-Za-z0-9_]*$/.test(title)) return title
  const words = title.replace(/_/g, ' ').replace(/([a-z0-9])([A-Z])/g, '$1 $2').toLowerCase()
  return words.charAt(0).toUpperCase() + words.slice(1)
}

export function ArrayFieldTitleTemplate({ title }: ArrayFieldTitleProps) {
  return title ? <legend className="mb-1 font-semibold text-aeblack-800">{listTitle(title)}</legend> : null
}

export function ArrayFieldDescriptionTemplate({ description }: ArrayFieldDescriptionProps) {
  return description ? <p className="text-sm text-aeblack-600">{description}</p> : null
}

export function ArrayFieldTemplate({ title, items, canAdd, onAddClick, disabled, readonly, rawErrors, fieldPathId, schema, uiSchema }: ArrayFieldTemplateProps) {
  const t = useUiStrings()
  const description = (uiSchema?.['ui:description'] as string | undefined) ?? schema.description
  const error = rawErrors?.length ? [...new Set(rawErrors)].join(' ') : ''
  return (
    <fieldset id={fieldPathId.$id} className="flex flex-col gap-4">
      {title && <legend className="mb-1 font-semibold text-aeblack-800">{listTitle(title)}</legend>}
      {description && <p className="text-sm text-aeblack-600">{description}</p>}
      <div className="flex flex-col gap-4">{items}</div>
      {error && <FieldErrorLine text={error} />}
      {canAdd && !readonly && (
        <div>
          <AegovButton className="gold-text" appearance="outline" size="sm" isDisabled={disabled} onAegovButtonClick={() => onAddClick()}>
            <PlusIcon className="size-4" />
            {t('addItem')}
          </AegovButton>
        </div>
      )}
    </fieldset>
  )
}

export function ArrayFieldItemButtonsTemplate({ hasMoveUp, hasMoveDown, hasRemove, hasCopy, onMoveUpItem, onMoveDownItem, onRemoveItem, onCopyItem, disabled, readonly }: ArrayFieldItemButtonsTemplateProps) {
  const t = useUiStrings()
  const off = disabled || readonly
  return (
    <div className="flex gap-1">
      {(hasMoveUp || hasMoveDown) && (
        <>
          <AegovButton appearance="soft" variant="neutral-max" size="sm" isIcon isDisabled={off || !hasMoveUp} aria-label={t('moveUp')} onAegovButtonClick={() => onMoveUpItem()}>
            <ArrowUpIcon className="size-4" />
          </AegovButton>
          <AegovButton appearance="soft" variant="neutral-max" size="sm" isIcon isDisabled={off || !hasMoveDown} aria-label={t('moveDown')} onAegovButtonClick={() => onMoveDownItem()}>
            <ArrowDownIcon className="size-4" />
          </AegovButton>
        </>
      )}
      {hasCopy && (
        <AegovButton appearance="soft" variant="neutral-max" size="sm" isDisabled={off} onAegovButtonClick={() => onCopyItem()}>
          {t('copy')}
        </AegovButton>
      )}
      {hasRemove && (
        <AegovButton appearance="soft" variant="danger" size="sm" isIcon isDisabled={off} aria-label={t('remove')} onAegovButtonClick={() => onRemoveItem()}>
          <TrashIcon className="size-4" />
        </AegovButton>
      )}
    </div>
  )
}

export function ArrayFieldItemTemplate({ children, buttonsProps, hasToolbar, index }: ArrayFieldItemTemplateProps) {
  const t = useUiStrings()
  return (
    <div className="rounded-xl border border-aeblack-100 bg-whitely-50 p-4" role="group" aria-label={t('item', { n: index + 1 })}>
      <div className="mb-3 flex items-center justify-between gap-2">
        <span className="text-sm font-semibold text-aeblack-500">{t('item', { n: index + 1 })}</span>
        {hasToolbar && <ArrayFieldItemButtonsTemplate {...buttonsProps} />}
      </div>
      {children}
    </div>
  )
}

/** Error summary shown above the form on a failed submit (RJSF then focuses the first invalid field). */
/**
 * The summary text of an error. Validation errors already read "Title: message"; errors added from outside the form
 * (server field errors, service terms) arrive as "<.path> message", so name the field from the schema instead.
 */
function errorText(e: ErrorListProps['errors'][number], schema: ErrorListProps['schema'], uiSchema: ErrorListProps['uiSchema']): string {
  const stack = e.stack ?? ''
  if (!e.property || !stack.startsWith(e.property)) return stack
  let node: unknown = schema
  let ui: unknown = uiSchema
  let title: string | undefined
  let key = ''
  for (const part of e.property.split(/[.[\]]+/).filter(Boolean)) {
    key = part
    const props = (node as { properties?: Record<string, unknown> } | undefined)?.properties
    node = props?.[part] ?? (node as { items?: unknown } | undefined)?.items
    ui = (ui as Record<string, unknown> | undefined)?.[part]
    const uiTitle = (ui as Record<string, unknown> | undefined)?.['ui:title']
    title = typeof uiTitle === 'string' ? uiTitle : ((node as { title?: string } | undefined)?.title ?? undefined)
  }
  return `${title || key}: ${e.message ?? stack.slice(e.property.length).trim()}`
}

export function ErrorListTemplate({ errors, schema, uiSchema }: ErrorListProps) {
  const t = useUiStrings()
  return (
    <AegovCallout variant="error" className="mb-6" role="alert">
      <p className="font-semibold">{t('fixErrors')}</p>
      <ul className="mt-1 list-disc ps-5">
        {errors.map((e, i) => {
          // Error summary entries link to their field (GOV error-summary pattern): RJSF ids are root_<path>.
          const id = e.property ? `root${e.property.replace(/[.[\]]+/g, '_').replace(/_$/, '')}` : undefined
          return (
            <li key={i}>
              {id ? (
                <a
                  href={`#${id}`}
                  // The callout's own red (as its title), not the site's link colour: the links belong to the error box.
                  className="rounded-sm text-inherit underline decoration-current/40 decoration-1 underline-offset-4 transition-colors hover:decoration-current focus-visible:decoration-current"
                  onClick={(ev) => {
                    const el = document.getElementById(id) ?? document.querySelector<HTMLElement>(`[field-id="${id}"]`)
                    if (!el) return
                    ev.preventDefault()
                    el.scrollIntoView({ block: 'center' })
                    el.focus({ preventScroll: true })
                  }}
                >
                  {errorText(e, schema, uiSchema)}
                </a>
              ) : (
                errorText(e, schema, uiSchema)
              )}
            </li>
          )
        })}
      </ul>
    </AegovCallout>
  )
}

function FieldErrorLine({ text }: { text: string }) {
  return (
    <p className="flex items-start gap-1 text-sm font-medium text-danger">
      <ErrorIcon className="mt-0.5 size-4 shrink-0" />
      {text}
    </p>
  )
}

/** Used by RJSF for container-level errors (widgets show their own via errorMessage). */
export function FieldErrorTemplate({ errors }: FieldErrorProps) {
  if (!errors?.length) return null
  return (
    <div role="alert" className="mt-1.5 flex flex-col gap-1">
      {errors.map((e, i) => (typeof e === 'string' ? <FieldErrorLine key={i} text={e} /> : <div key={i}>{e}</div>))}
    </div>
  )
}

export function FieldHelpTemplate({ help, fieldPathId }: FieldHelpProps) {
  if (!help) return null
  return (
    <div id={`${fieldPathId.$id}__help`} className="mt-1.5 text-sm text-aeblack-500">
      {help}
    </div>
  )
}

export function TitleFieldTemplate({ id, title }: TitleFieldProps) {
  return (
    <h2 id={id} className="text-xl font-bold text-aeblack-800">
      {title}
    </h2>
  )
}

export function DescriptionFieldTemplate({ id, description }: DescriptionFieldProps) {
  if (!description) return null
  return (
    <div id={id} className="text-sm text-aeblack-600">
      {description}
    </div>
  )
}

export function UnsupportedFieldTemplate({ reason }: UnsupportedFieldProps) {
  const t = useUiStrings()
  return (
    <AegovCallout variant="warning">
      {t('unsupported')} {reason}
    </AegovCallout>
  )
}

/** additionalProperties: editable key + value + remove. */
export function WrapIfAdditionalTemplate({ children, id, label, onKeyRename, onRemoveProperty, disabled, readonly, schema }: WrapIfAdditionalTemplateProps) {
  const t = useUiStrings()
  const additional = Object.prototype.hasOwnProperty.call(schema, '__additional_property')
  if (!additional) return <>{children}</>
  return (
    <div className="grid grid-cols-pair-action items-end gap-3">
      <AegovInput fieldId={`${id}-key`} value={label} isDisabled={disabled || readonly} aria-label={t('key')} onAegovInputChange={(e) => onKeyRename(e.detail.value)} />
      <div>{children}</div>
      <AegovButton appearance="soft" variant="danger" size="sm" isIcon isDisabled={disabled || readonly} aria-label={t('remove')} onAegovButtonClick={() => onRemoveProperty()}>
        <TrashIcon className="size-4" />
      </AegovButton>
    </div>
  )
}

export function MultiSchemaFieldTemplate({ selector, optionSchemaField }: MultiSchemaFieldTemplateProps) {
  return (
    <div className="flex flex-col gap-4">
      {selector}
      {optionSchemaField}
    </div>
  )
}

export function OptionalDataControlsTemplate({ label, onAddClick, onRemoveClick }: OptionalDataControlsTemplateProps) {
  const t = useUiStrings()
  if (onAddClick)
    return (
      <AegovButton className="gold-text" appearance="outline" size="sm" onAegovButtonClick={() => onAddClick()}>
        <PlusIcon className="size-4" />
        {t('addItem')} {label}
      </AegovButton>
    )
  if (onRemoveClick)
    return (
      <AegovButton appearance="soft" variant="danger" size="sm" onAegovButtonClick={() => onRemoveClick()}>
        {t('remove')} {label}
      </AegovButton>
    )
  return null
}

export function SubmitButton({ uiSchema }: SubmitButtonProps) {
  const t = useUiStrings()
  const { submitText, norender } = getSubmitButtonOptions(uiSchema)
  if (norender) return null
  return (
    <div className="pt-2">
      <AegovButton type="submit" size="lg">
        {submitText && submitText !== 'Submit' ? submitText : t('submit')}
      </AegovButton>
    </div>
  )
}

type IconKind = 'add' | 'remove' | 'up' | 'down' | 'copy' | 'clear'

function IconAction({ kind, onClick, disabled, className }: IconButtonProps & { kind: IconKind }) {
  const t = useUiStrings()
  const label = { add: t('addItem'), remove: t('remove'), up: t('moveUp'), down: t('moveDown'), copy: t('copy'), clear: t('clear') }[kind]
  const icon = { add: <PlusIcon className="size-4" />, remove: <TrashIcon className="size-4" />, up: <ArrowUpIcon className="size-4" />, down: <ArrowDownIcon className="size-4" />, copy: null, clear: <CloseIcon className="size-4" /> }[kind]
  const iconOnly = !!icon && kind !== 'add'
  return (
    <AegovButton
      className={className}
      appearance={kind === 'add' ? 'outline' : 'soft'}
      variant={kind === 'remove' ? 'danger' : kind === 'add' ? 'primary' : 'neutral-max'}
      size="sm"
      isIcon={iconOnly}
      isDisabled={disabled}
      aria-label={label}
      onAegovButtonClick={(e) => onClick?.(e.detail as never)}
    >
      {icon}
      {!iconOnly && label}
    </AegovButton>
  )
}

export function AddButton(p: IconButtonProps) {
  return <IconAction {...p} kind="add" />
}
export function RemoveButton(p: IconButtonProps) {
  return <IconAction {...p} kind="remove" />
}
export function MoveUpButton(p: IconButtonProps) {
  return <IconAction {...p} kind="up" />
}
export function MoveDownButton(p: IconButtonProps) {
  return <IconAction {...p} kind="down" />
}
export function CopyButton(p: IconButtonProps) {
  return <IconAction {...p} kind="copy" />
}
export function ClearButton(p: IconButtonProps) {
  return <IconAction {...p} kind="clear" />
}
