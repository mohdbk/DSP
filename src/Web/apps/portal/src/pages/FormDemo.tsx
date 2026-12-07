import { useLocale } from '@dsp/shared'
import { PageHeader, Panel, SchemaForm, Surface, type RJSFSchema, type UiSchema } from '@dsp/ui'
import { useState } from 'react'
import { demoForm } from '../catalog/demoForm'

/** /dev/form-demo: the JSON Schema renderer (AEGOV theme) with a sample schema covering every widget type. */
export default function FormDemo() {
  const { t, defaultLanguage } = useLocale()
  const [data, setData] = useState<Record<string, unknown>>({})
  const [submitted, setSubmitted] = useState<{ data: unknown; files: string[] }>()
  return (
    <main id="main-content" className="aegov-container pt-8 pb-16">
      <PageHeader title={t('demo.title')} lead={t('demo.leadAegov')} />
      <div className="grid grid-cols-1 gap-8 lg:grid-cols-main-aside">
        <Surface>
          <SchemaForm
            schema={demoForm.schema as RJSFSchema}
            uiSchema={demoForm.uiSchema as UiSchema}
            fallbackLanguage={defaultLanguage}
            formData={data}
            onChange={(e) => setData((e.formData ?? {}) as Record<string, unknown>)}
            onSubmit={(d, files) => setSubmitted({ data: d, files: Object.values(files).map((f) => f.name) })}
          />
        </Surface>
        <aside className="min-w-0">
          <Panel title={t('demo.result')} id="demo-result">
            <pre dir="ltr" className="max-h-panel overflow-auto rounded-lg bg-whitely-200 p-4 text-xs text-aeblack-800">
              {JSON.stringify(submitted ?? data, null, 2)}
            </pre>
          </Panel>
        </aside>
      </div>
    </main>
  )
}
