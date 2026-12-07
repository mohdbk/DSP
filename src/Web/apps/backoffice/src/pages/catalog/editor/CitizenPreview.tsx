/*
 * Citizen form preview — the ONE place the back office renders AEGOV components: the portal's RJSF
 * AEGOV theme from @dsp/ui (SchemaForm), so staff see exactly what citizens see
 * (docs/frontend-standards.md §1). Loaded lazily so AEGOV code only ships with the form tab.
 */
import { SchemaForm, type RJSFSchema, type UiSchema } from '@dsp/ui'
import { useState } from 'react'
/* The portal's appearance layer, loaded only with this lazy chunk: in dark mode it mirrors the AEGOV colour ramps on
   AEGOV shadow-DOM hosts (inputs, selects, date pickers…), whose own `.dark` rules cannot see `html.dark`. Its
   selectors target AEGOV elements and portal-only tokens, so nothing else in the back office changes. */
import '../../../../../../packages/ui/src/display.css'

export default function CitizenPreview({ schema, uiSchema, language, fallbackLanguage }: { schema: Record<string, unknown>; uiSchema: Record<string, unknown>; language: string; fallbackLanguage: string }) {
  const [data, setData] = useState<Record<string, unknown>>({})
  return (
    <SchemaForm
      schema={schema as RJSFSchema}
      uiSchema={uiSchema as UiSchema}
      language={language}
      fallbackLanguage={fallbackLanguage}
      formData={data}
      onChange={(e) => setData((e.formData ?? {}) as Record<string, unknown>)}
      onSubmit={() => undefined}
    />
  )
}
