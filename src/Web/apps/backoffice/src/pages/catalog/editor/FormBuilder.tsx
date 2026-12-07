import { useLocale } from '@/shared'
import { ArrowDownIcon, ArrowUpIcon, FolderSimplePlusIcon, PlusIcon, TrashIcon } from '@phosphor-icons/react'
import { ServerCombobox } from '@/components/app/ServerCombobox'
import { CheckboxInput, LField, RadioChoice, SelectInput, TextInput } from '@/components/fields'
import { useEmptyL } from '@/components/useEmptyL'
import { Accordion, AccordionContent, AccordionItem, AccordionTrigger } from '@/components/ui/accordion'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { referenceAdminApi, type ReferenceListSummary } from '../../reference/api'
import { FIELD_TYPES, keyFrom, type BuilderField, type BuilderModel, type BuilderSection, type ChoiceOption } from './formModel'

const move = <T,>(list: T[], i: number, by: -1 | 1): T[] => {
  const j = i + by
  if (j < 0 || j >= list.length) return list
  const next = [...list]
  ;[next[i], next[j]] = [next[j], next[i]]
  return next
}

/** Reorder / remove buttons for a row (fields and groups). */
function RowTools({ index, count, onMove, onRemove, label }: { index: number; count: number; onMove: (by: -1 | 1) => void; onRemove: () => void; label: string }) {
  const { t } = useLocale()
  return (
    <span className="flex shrink-0 items-center gap-0.5">
      <Button type="button" variant="ghost" size="icon-sm" disabled={index === 0} aria-label={t('formBuilder.moveUp', { name: label })} onClick={() => onMove(-1)}>
        <ArrowUpIcon aria-hidden="true" />
      </Button>
      <Button type="button" variant="ghost" size="icon-sm" disabled={index === count - 1} aria-label={t('formBuilder.moveDown', { name: label })} onClick={() => onMove(1)}>
        <ArrowDownIcon aria-hidden="true" />
      </Button>
      <Button type="button" variant="ghost" size="icon-sm" className="text-muted-foreground hover:text-destructive" aria-label={t('formBuilder.remove', { name: label })} onClick={onRemove}>
        <TrashIcon aria-hidden="true" />
      </Button>
    </span>
  )
}

function OptionsEditor({ id, options, onChange }: { id: string; options: ChoiceOption[]; onChange: (o: ChoiceOption[]) => void }) {
  const { t } = useLocale()
  const emptyL = useEmptyL()
  return (
    <fieldset className="flex flex-col gap-3">
      <legend className="mb-1 text-sm font-medium">{t('formBuilder.options')}</legend>
      {options.map((o, i) => (
        <div key={i} className="flex flex-col gap-2 rounded-lg border p-3">
          <div className="flex items-end gap-2">
            <TextInput id={`${id}-opt-${i}-value`} label={t('formBuilder.optionValue')} hint={t('formBuilder.optionValueHint')} isRequired dir="ltr" className="flex-1" value={o.value} onChange={(value) => onChange(options.map((x, j) => (j === i ? { ...x, value } : x)))} />
            <RowTools index={i} count={options.length} label={o.value} onMove={(by) => onChange(move(options, i, by))} onRemove={() => onChange(options.filter((_, j) => j !== i))} />
          </div>
          <LField id={`${id}-opt-${i}-label`} label={t('formBuilder.optionLabel')} isRequired value={o.label} onChange={(label) => onChange(options.map((x, j) => (j === i ? { ...x, label } : x)))} />
        </div>
      ))}
      <Button type="button" variant="outline" size="sm" className="self-start" onClick={() => onChange([...options, { value: '', label: emptyL() }])}>
        <PlusIcon aria-hidden="true" />
        {t('formBuilder.addOption')}
      </Button>
    </fieldset>
  )
}

function FieldEditor({ id, field, keys, onChange }: { id: string; field: BuilderField; keys: string[]; onChange: (f: BuilderField) => void }) {
  const { t, l } = useLocale()
  return (
    <div className="flex flex-col gap-4">
      <LField
        id={`${id}-label`}
        label={t('formBuilder.label')}
        isRequired
        value={field.label}
        onChange={(label) => onChange({ ...field, label, key: field.key || keyFrom(label.en ?? '', keys) })}
      />
      <div className="grid gap-4 md:grid-cols-2">
        <SelectInput
          id={`${id}-type`}
          label={t('formBuilder.type')}
          isRequired
          value={field.type}
          onChange={(type) => onChange({ ...field, type: type as BuilderField['type'], ...(type === 'choice' && !field.list && !field.options ? { options: [] } : {}) })}
          options={FIELD_TYPES.map((x) => ({ value: x, label: t(`formBuilder.types.${x}`) }))}
        />
        <TextInput
          id={`${id}-key`}
          label={t('formBuilder.key')}
          hint={t('formBuilder.keyHint')}
          isRequired
          dir="ltr"
          value={field.key}
          error={field.key && keys.includes(field.key) ? t('formBuilder.keyTaken') : !/^[A-Za-z][A-Za-z0-9_]*$/.test(field.key) ? t('formBuilder.keyFormat') : undefined}
          onChange={(key) => onChange({ ...field, key: key.replace(/[^A-Za-z0-9_]/g, '') })}
        />
      </div>
      <CheckboxInput id={`${id}-required`} label={t('formBuilder.required')} checked={field.required} onChange={(required) => onChange({ ...field, required })} />
      <LField id={`${id}-help`} label={t('formBuilder.help')} hint={t('formBuilder.helpHint')} value={field.help} onChange={(help) => onChange({ ...field, help })} />
      {field.type === 'choice' && (
        <div className="flex flex-col gap-4 rounded-lg border border-dashed p-3">
          <RadioChoice
            id={`${id}-source`}
            label={t('formBuilder.choicesFrom')}
            value={field.list !== undefined ? 'list' : 'options'}
            onChange={(v) => onChange(v === 'list' ? { ...field, list: field.list ?? '', options: undefined } : { ...field, list: undefined, options: field.options ?? [] })}
            options={[
              { value: 'list', label: t('formBuilder.fromList') },
              { value: 'options', label: t('formBuilder.fromOptions') },
            ]}
          />
          {field.list !== undefined ? (
            <ServerCombobox<ReferenceListSummary>
              id={`${id}-list`}
              label={t('formBuilder.list')}
              hint={t('formBuilder.listHint')}
              isRequired
              value={field.list || null}
              onChange={(v) => onChange({ ...field, list: v ?? '' })}
              fetcher={referenceAdminApi.listsPage}
              valueOf={(x) => x.code}
              labelOf={(x) => l(x.name) || x.code}
              detailOf={(x) => x.code}
            />
          ) : (
            <OptionsEditor id={id} options={field.options ?? []} onChange={(options) => onChange({ ...field, options })} />
          )}
        </div>
      )}
    </div>
  )
}

/**
 * Visual form designer: groups of fields (label in every language, type, required, help, choices from a reference
 * list or fixed options). Generates the JSON Schema + UI schema the portal renders; the raw JSON stays available.
 */
export function FormBuilder({ model, onChange }: { model: BuilderModel; onChange: (m: BuilderModel) => void }) {
  const { t, l } = useLocale()
  const emptyL = useEmptyL()
  const setSection = (i: number, s: BuilderSection) => onChange({ sections: model.sections.map((x, j) => (j === i ? s : x)) })
  const groupKeys = model.sections.map((s) => s.key).filter(Boolean)

  return (
    <div className="flex flex-col gap-4">
      {model.sections.map((section, si) => {
        const sectionName = section.key ? l(section.title) || section.key : t('formBuilder.ungrouped')
        return (
          <section key={si} className="flex flex-col gap-4 rounded-xl border bg-card p-4 shadow-xs" aria-label={sectionName}>
            <header className="flex flex-wrap items-start justify-between gap-2">
              {section.key ? (
                <div className="flex min-w-0 flex-1 flex-col gap-3">
                  <LField
                    id={`sec-${si}-title`}
                    label={t('formBuilder.groupTitle')}
                    isRequired
                    value={section.title}
                    onChange={(title) => setSection(si, { ...section, title })}
                  />
                  <CheckboxInput id={`sec-${si}-required`} label={t('formBuilder.groupRequired')} checked={section.required} onChange={(required) => setSection(si, { ...section, required })} />
                </div>
              ) : (
                <h3 className="text-sm font-semibold text-muted-foreground">{t('formBuilder.ungrouped')}</h3>
              )}
              <RowTools
                index={si}
                count={model.sections.length}
                label={sectionName}
                onMove={(by) => onChange({ sections: move(model.sections, si, by) })}
                onRemove={() => onChange({ sections: model.sections.filter((_, j) => j !== si) })}
              />
            </header>
            {section.fields.length > 0 && (
              <Accordion type="multiple" className="rounded-lg border">
                {section.fields.map((field, fi) => {
                  const keys = section.fields.filter((_, j) => j !== fi).map((f) => f.key)
                  const name = l(field.label) || field.key || t('formBuilder.newField')
                  return (
                    <AccordionItem key={fi} value={`f-${fi}`} className="px-3">
                      <div className="flex items-center gap-2">
                        <AccordionTrigger className="min-w-0 flex-1 py-3 hover:no-underline">
                          <span className="flex min-w-0 flex-wrap items-center gap-2 text-start">
                            <span className="truncate font-medium">{name}</span>
                            <Badge variant="outline" className="font-normal">
                              {t(`formBuilder.types.${field.type}`)}
                            </Badge>
                            {field.required && <Badge variant="secondary">{t('formBuilder.requiredShort')}</Badge>}
                          </span>
                        </AccordionTrigger>
                        <RowTools
                          index={fi}
                          count={section.fields.length}
                          label={name}
                          onMove={(by) => setSection(si, { ...section, fields: move(section.fields, fi, by) })}
                          onRemove={() => setSection(si, { ...section, fields: section.fields.filter((_, j) => j !== fi) })}
                        />
                      </div>
                      <AccordionContent className="pb-4">
                        <FieldEditor id={`sec-${si}-f-${fi}`} field={field} keys={keys} onChange={(f) => setSection(si, { ...section, fields: section.fields.map((x, j) => (j === fi ? f : x)) })} />
                      </AccordionContent>
                    </AccordionItem>
                  )
                })}
              </Accordion>
            )}
            <Button
              type="button"
              variant="outline"
              size="sm"
              className="self-start"
              onClick={() => setSection(si, { ...section, fields: [...section.fields, { key: '', type: 'text', label: emptyL(), required: false }] })}
            >
              <PlusIcon aria-hidden="true" />
              {t('formBuilder.addField')}
            </Button>
          </section>
        )
      })}
      <Button
        type="button"
        variant="outline"
        className="self-start"
        onClick={() => onChange({ sections: [...model.sections, { key: keyFrom(`group ${groupKeys.length + 1}`, groupKeys), title: emptyL(), required: true, fields: [] }] })}
      >
        <FolderSimplePlusIcon aria-hidden="true" />
        {t('formBuilder.addGroup')}
      </Button>
    </div>
  )
}
