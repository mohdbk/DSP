import { AegovButton, AegovModal, AegovRadio, AegovRadioGroup } from '@aegov/designsystem-react'
import { AccessibilityIcon, CloseIcon } from '@dsp/ui'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { useDisplaySettings, type ContrastPreference, type MotionPreference, type TextSizePreference } from '../lib/displaySettings'

/**
 * Display settings (government accessibility requirement): contrast, text size
 * (100/112/125/150 %) and motion, as AEGOV pill radio groups. Used by the accessibility page and the panel.
 */
export function AccessibilitySettings() {
  const { t } = useTranslation()
  const [settings, update] = useDisplaySettings()
  const group = <V extends string>(name: string, label: string, value: V, options: Array<{ id: V; label: string }>, onChange: (v: V) => void) => (
    <AegovRadioGroup name={name} label={label} appearance="pills" orientation="horizontal" onAegovRadioGroupChange={(e) => e.detail.value && onChange(e.detail.value as V)}>
      {options.map((o) => (
        <AegovRadio key={o.id} value={o.id} label={o.label} isChecked={value === o.id} />
      ))}
    </AegovRadioGroup>
  )
  return (
    <div className="flex flex-col gap-6">
      {group<ContrastPreference>('a11y-contrast', t('a11y.contrast'), settings.contrast, [
        { id: 'standard', label: t('a11y.standard') },
        { id: 'high', label: t('a11y.high') },
      ], (contrast) => update({ contrast }))}
      {group<TextSizePreference>('a11y-text', t('a11y.textSize'), settings.textSize, [
        { id: 'base', label: 'A (100%)' },
        { id: 'lg', label: 'A+ (112%)' },
        { id: 'xl', label: 'A++ (125%)' },
        { id: 'xxl', label: 'A+++ (150%)' },
      ], (textSize) => update({ textSize }))}
      {group<MotionPreference>('a11y-motion', t('a11y.motion'), settings.motion, [
        { id: 'auto', label: t('a11y.motionAuto') },
        { id: 'reduce', label: t('a11y.motionReduce') },
      ], (motion) => update({ motion }))}
    </div>
  )
}

/** Accessibility tools in an AEGOV modal (opened from a button; the portal's top bar links to the page instead). */
export function AccessibilityButton({ className, iconOnly, labelClassName, iconClassName = 'size-5 text-primary-700' }: { className?: string; iconOnly?: boolean; labelClassName?: string; iconClassName?: string }) {
  const { t } = useTranslation()
  const [open, setOpen] = useState(false)

  return (
    <>
      <AegovButton appearance="link" variant="neutral-max" size="sm" isIcon={iconOnly} className={className} aria-label={iconOnly ? t('a11y.options') : undefined} aria-expanded={open ? 'true' : 'false'} aria-haspopup="dialog" onAegovButtonClick={() => setOpen(true)}>
        {/* Wrapped: AEGOV sizes directly slotted SVGs (20 px) from inside its shadow root, which outranks iconClassName. */}
        <span aria-hidden="true" className="inline-flex">
          <AccessibilityIcon className={iconClassName} weight={open ? 'fill' : 'regular'} />
        </span>
        {!iconOnly && <span className={labelClassName}>{t('a11y.button')}</span>}
      </AegovButton>
      <AegovModal isOpen={open} label={t('a11y.title')} size="sm" onAegovModalClose={() => setOpen(false)}>
        {/* Rendered only while open: its heading must not sit before the page h1 in the document outline. */}
        {open && (
          <div className="flex flex-col gap-6">
            <div className="flex items-start justify-between gap-4">
              <h2 className="text-xl font-bold text-aeblack-800">{t('a11y.title')}</h2>
              <AegovButton appearance="link" variant="neutral-max" size="sm" isIcon aria-label={t('a11y.close')} onAegovButtonClick={() => setOpen(false)}>
                <CloseIcon aria-hidden="true" className="size-5" />
              </AegovButton>
            </div>
            <AccessibilitySettings />
            <div>
              <AegovButton onAegovButtonClick={() => setOpen(false)}>{t('a11y.done')}</AegovButton>
            </div>
          </div>
        )}
      </AegovModal>
    </>
  )
}
