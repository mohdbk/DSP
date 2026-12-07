import { useLocale, type ApplicationForm, type ServiceDocument } from '@/shared'
import { ArrowSquareOutIcon, EyeIcon, InfoIcon, WarningIcon } from '@phosphor-icons/react'
import { lazy, Suspense, useMemo, useState } from 'react'
import { FormSection } from '@/components/app/Page'
import { TextAreaInput } from '@/components/fields'
import { Alert, AlertDescription, AlertTitle } from '@/components/ui/alert'
import { Skeleton } from '@/components/ui/skeleton'
import { Tabs, TabsContent, TabsList, TabsTrigger } from '@/components/ui/tabs'
import { PreviewBoundary } from './PreviewBoundary'
import { FormBuilder } from './FormBuilder'
import { fromSchema, toSchema, type BuilderModel } from './formModel'

const CitizenPreview = lazy(() => import('./CitizenPreview'))

function parse(text: string): { value?: Record<string, unknown>; error?: string } {
  try {
    const value = JSON.parse(text) as unknown
    if (!value || typeof value !== 'object' || Array.isArray(value)) return { error: 'expected a JSON object' }
    return { value: value as Record<string, unknown> }
  } catch (e) {
    return { error: (e as Error).message }
  }
}

/** The application form: a visual builder (or, for forms it cannot show, the raw JSON Schema + UI schema) beside a live citizen preview (portal AEGOV theme). */
export function FormTab({ doc, onChange }: { doc: ServiceDocument; onChange: (d: ServiceDocument) => void }) {
  const { t, lang, languages, defaultLanguage } = useLocale()
  const form: ApplicationForm = doc.application.form ?? { schema: { type: 'object', properties: {} }, uiSchema: {} }
  const [schemaText, setSchemaText] = useState(() => JSON.stringify(form.schema, null, 2))
  const [uiText, setUiText] = useState(() => JSON.stringify(form.uiSchema, null, 2))
  const [previewLang, setPreviewLang] = useState(lang)
  const schema = parse(schemaText)
  const ui = parse(uiText)
  const previewDir = languages.find((x) => x.code === previewLang)?.dir ?? 'ltr'
  // The builder works on a model of the schema; a schema it cannot represent is edited as JSON only.
  const model = useMemo(() => (schema.value && ui.value ? fromSchema(schema.value, ui.value) : null), [schema.value, ui.value])
  const [view, setView] = useState<'builder' | 'json'>(() => (fromSchema(form.schema, form.uiSchema) ? 'builder' : 'json'))
  const setModel = (next: BuilderModel) => {
    const built = toSchema(next)
    const nextSchema = JSON.stringify(built.schema, null, 2)
    const nextUi = JSON.stringify(built.uiSchema, null, 2)
    setSchemaText(nextSchema)
    setUiText(nextUi)
    commit(nextSchema, nextUi)
  }

  const commit = (nextSchema: string, nextUi: string) => {
    const s = parse(nextSchema)
    const u = parse(nextUi)
    if (s.value && u.value) onChange({ ...doc, application: { ...doc.application, form: { schema: s.value, uiSchema: u.value } } })
  }

  if (doc.application.mode === 'external') {
    return (
      <Alert variant="info">
        <ArrowSquareOutIcon aria-hidden="true" />
        <AlertTitle>{t('editor.external')}</AlertTitle>
        <AlertDescription>{t('editor.externalFormNote')}</AlertDescription>
      </Alert>
    )
  }

  return (
    <div className="grid items-start gap-6 xl:grid-cols-2">
      <FormSection title={t('editor.formDefinition')}>
        <Tabs value={model ? view : 'json'} onValueChange={(v) => setView(v as 'builder' | 'json')}>
          <TabsList>
            <TabsTrigger value="builder" disabled={!model}>
              {t('formBuilder.builder')}
            </TabsTrigger>
            <TabsTrigger value="json">{t('formBuilder.advanced')}</TabsTrigger>
          </TabsList>
          {!model && schema.value && ui.value && (
            <Alert variant="info" className="mt-3">
              <InfoIcon aria-hidden="true" />
              <AlertDescription>{t('formBuilder.unsupported')}</AlertDescription>
            </Alert>
          )}
          <TabsContent value="builder" className="mt-4">
            {model && <FormBuilder model={model} onChange={setModel} />}
          </TabsContent>
          <TabsContent value="json" className="mt-4 flex flex-col gap-5">
        <TextAreaInput
          id="form-schema"
          label={t('editor.schema')}
          hint={t('formBuilder.schemaHint')}
          isRequired
          mono
          rows={18}
          dir="ltr"
          value={schemaText}
          error={schema.error ? t('editor.invalidJson', { message: schema.error }) : undefined}
          onChange={(v) => {
            setSchemaText(v)
            commit(v, uiText)
          }}
        />
        <TextAreaInput
          id="form-ui"
          label={t('editor.uiSchema')}
          isRequired
          mono
          rows={12}
          dir="ltr"
          value={uiText}
          error={ui.error ? t('editor.invalidJson', { message: ui.error }) : undefined}
          onChange={(v) => {
            setUiText(v)
            commit(schemaText, v)
          }}
        />
          </TabsContent>
        </Tabs>
      </FormSection>
      <section className="rounded-xl border bg-card p-5 shadow-xs xl:sticky xl:top-20">
        <header className="mb-4 flex flex-wrap items-center justify-between gap-3">
          <div className="space-y-1">
            <h2 className="flex items-center gap-2 text-base font-semibold">
              <EyeIcon className="size-5 text-primary" aria-hidden="true" />
              {t('editor.preview')}
            </h2>
            <p className="flex items-center gap-1 text-xs text-muted-foreground">
              <InfoIcon className="size-4" aria-hidden="true" />
              {t('editor.previewNote')}
            </p>
          </div>
          {languages.length > 1 && (
            <Tabs value={previewLang} onValueChange={setPreviewLang}>
              <TabsList aria-label={t('editor.previewLanguage')}>
                {languages.map((x) => (
                  <TabsTrigger key={x.code} value={x.code} lang={x.code}>
                    {x.nativeName}
                  </TabsTrigger>
                ))}
              </TabsList>
            </Tabs>
          )}
        </header>
        {schema.value && ui.value ? (
          <div lang={previewLang} dir={previewDir} className="min-w-0 overflow-hidden rounded-lg border border-dashed bg-background p-5">
            <PreviewBoundary key={schemaText + uiText + previewLang}>
              <Suspense fallback={<Skeleton className="h-64 w-full" />}>
                <CitizenPreview key={previewLang} schema={schema.value} uiSchema={ui.value} language={previewLang} fallbackLanguage={defaultLanguage} />
              </Suspense>
            </PreviewBoundary>
          </div>
        ) : (
          <Alert variant="warning">
            <WarningIcon aria-hidden="true" />
            <AlertDescription>{t('editor.invalidJson', { message: schema.error ?? ui.error ?? '' })}</AlertDescription>
          </Alert>
        )}
      </section>
    </div>
  )
}
