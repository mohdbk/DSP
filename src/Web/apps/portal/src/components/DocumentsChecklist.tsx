import { AegovAccordion, AegovAccordionItem, AegovCheckbox } from '@aegov/designsystem-react'
import { useLocale, type DocumentGroup } from '@dsp/shared'
import { Inset, ProgressRing, SealCheckIcon } from '@dsp/ui'
import { useState } from 'react'

/** Ticked documents per service, saved on this device. */
function useChecklist(slug: string) {
  const key = `dsp.checklist.${slug}`
  const [checked, setChecked] = useState<Set<string>>(() => {
    try {
      return new Set(JSON.parse(window.localStorage.getItem(key) ?? '[]') as string[])
    } catch {
      return new Set()
    }
  })
  const toggle = (id: string, on: boolean) =>
    setChecked((prev) => {
      const next = new Set(prev)
      if (on) next.add(id)
      else next.delete(id)
      try {
        window.localStorage.setItem(key, JSON.stringify([...next]))
      } catch {
        // storage unavailable
      }
      return next
    })
  return { checked, toggle }
}

/**
 * A document name is a short checklist label. Migrated entries sometimes hold a whole list in the name: the first line
 * becomes the label and the rest is offered as "Details", so the checklist stays scannable.
 */
function splitName(text: string): { label: string; details: string[] } {
  const lines = text.split(/\r?\n/).map((s) => s.trim()).filter(Boolean)
  const label = (lines[0] ?? '').replace(/[:：]\s*$/, '')
  return { label, details: lines.slice(1) }
}

/** Interactive documents checklist (reference: "0 of 11 ready") with an animated progress ring. */
export function DocumentsChecklist({ slug, groups }: { slug: string; groups: DocumentGroup[] }) {
  const { t, l, formatNumber } = useLocale()
  const { checked, toggle } = useChecklist(slug)
  const all = groups.flatMap((g, gi) => g.documents.map((d) => `${gi}:${d.code}`))
  const ready = all.filter((id) => checked.has(id)).length
  const done = all.length > 0 && ready === all.length
  return (
    <div className="flex flex-col gap-6">
      <Inset className="flex items-center gap-4 print:hidden">
        <ProgressRing value={ready} max={all.length}>
          {done ? <SealCheckIcon className="size-6 text-success" /> : `${formatNumber(ready)}/${formatNumber(all.length)}`}
        </ProgressRing>
        <div className="min-w-0">
          <p className="font-bold text-aeblack-800" role="status" aria-live="polite">
            {t('detail.documentsProgress', { ready, total: all.length })}
          </p>
          <p className="text-sm text-aeblack-600">{done ? t('detail.documentsAllReady') : t('detail.documentsHint')}</p>
        </div>
      </Inset>
      {groups.map((g, gi) => (
        <div key={gi} className="flex flex-col gap-3">
          <h3 className="text-lg font-bold text-aeblack-800">{l(g.title)}</h3>
          {g.condition && <p className="text-sm text-aeblack-600">{l(g.condition)}</p>}
          {g.documents.map((d) => {
            const id = `${gi}:${d.code}`
            const { label, details } = splitName(l(d.name))
            const hint = [d.description ? l(d.description) : '', ...(d.subItems ?? []).map((s) => l(s))].filter(Boolean).join(' · ')
            return (
              <div key={id} className="flex flex-col gap-1.5">
                <AegovCheckbox
                  fieldId={`chk-${gi}-${d.code}`}
                  label={d.mandatory ? label : `${label} ${t('common.optional')}`}
                  hint={hint || undefined}
                  isChecked={checked.has(id)}
                  onAegovCheckboxChange={(e) => toggle(id, e.detail.checked)}
                />
                {details.length > 0 && (
                  <AegovAccordion headingLevel={4} className="ms-8">
                    <AegovAccordionItem heading={t('detail.documentDetails')}>
                      <ul className="flex list-disc flex-col gap-1.5 ps-5 text-aeblack-600">
                        {details.map((line, i) => (
                          <li key={i}>{line}</li>
                        ))}
                      </ul>
                    </AegovAccordionItem>
                  </AegovAccordion>
                )}
              </div>
            )
          })}
        </div>
      ))}
    </div>
  )
}
