import { AegovButton, AegovLink } from '@aegov/designsystem-react'
import { useLocale, useToast, localePath } from '@dsp/shared'
import { ArrowEndIcon, BellIcon, CheckIcon, CoinsIcon, CopyIcon, IconTile, QueueIcon, SuccessCheck, Surface, TrayIcon } from '@dsp/ui'
import { useEffect, useRef, useState } from 'react'

/**
 * Confirmation after an application is submitted: animated check, reference number with a copy button,
 * next steps and the way to track it. Focus moves to the heading so screen readers announce the outcome.
 */
export function SubmitSuccess({ applicationId, referenceNumber, serviceName, hasFee }: { applicationId: string; referenceNumber: string; serviceName: string; hasFee: boolean }) {
  const { t } = useLocale()
  const toast = useToast()
  const heading = useRef<HTMLHeadingElement>(null)
  const [copied, setCopied] = useState(false)
  const announced = useRef(false)

  useEffect(() => {
    // Bring the confirmation into view (the form was scrolled) and move focus to its heading.
    window.scrollTo({ top: 0 })
    heading.current?.focus({ preventScroll: true })
    if (announced.current) return
    announced.current = true
    toast.success(t('success.toast', { ref: referenceNumber }))
    // announce once
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [])

  const copy = async () => {
    try {
      await navigator.clipboard.writeText(referenceNumber)
      setCopied(true)
      toast.success(t('success.copied'))
      window.setTimeout(() => setCopied(false), 2500)
    } catch {
      // clipboard blocked: the number stays visible and selectable
    }
  }

  const steps = [
    { key: 'review', Icon: QueueIcon, title: t('success.step1Title'), text: t('success.step1Text') },
    ...(hasFee ? [{ key: 'pay', Icon: CoinsIcon, title: t('success.step2Title'), text: t('success.step2Text') }] : []),
    { key: 'track', Icon: BellIcon, title: t('success.step3Title'), text: t('success.step3Text') },
  ]

  return (
    <section aria-labelledby="success-h" className="mx-auto flex max-w-2xl flex-col items-center gap-6 py-8 text-center sm:py-12">
      <SuccessCheck />
      <div className="flex flex-col gap-2">
        <h1 id="success-h" ref={heading} tabIndex={-1} className="text-h4 leading-tight font-bold tracking-tight text-balance text-aeblack-800 focus:outline-none sm:text-h3">
          {t('success.title')}
        </h1>
        <p className="text-lg text-aeblack-600">{t('success.lead', { service: serviceName })}</p>
      </div>

      <div className="w-full">
        <Surface className="flex flex-col items-center gap-3 sm:flex-row sm:justify-between sm:text-start">
        <div>
          <p className="text-sm text-aeblack-500">{t('success.reference')}</p>
          <p className="font-inter text-h4 font-bold text-aeblack-800 tabular-nums select-all" dir="ltr">
            {referenceNumber}
          </p>
        </div>
        <AegovButton appearance="soft" variant="neutral-max" onAegovButtonClick={() => void copy()} aria-label={`${t('success.copy')}: ${referenceNumber}`}>
          {copied ? <CheckIcon className="size-5" /> : <CopyIcon className="size-5" />}
          {copied ? t('success.copiedShort') : t('success.copy')}
        </AegovButton>
        </Surface>
      </div>

      <div className="w-full text-start">
        <h2 className="mb-4 text-xl font-bold text-aeblack-800">{t('success.nextTitle')}</h2>
        <ol className="stagger-children flex flex-col gap-3">
          {steps.map((s) => (
            <li key={s.key}>
              <Surface className="flex gap-4">
                <IconTile icon={s.Icon} />
                <div>
                  <p className="font-bold text-aeblack-800">{s.title}</p>
                  <p className="text-aeblack-600">{s.text}</p>
                </div>
              </Surface>
            </li>
          ))}
        </ol>
      </div>

      <div className="flex w-full flex-col gap-3 sm:flex-row sm:justify-center">
        <AegovLink href={localePath(`/applications/${applicationId}`)} appearance="solid" variant="primary" size="lg">
          {t('success.view')}
          <ArrowEndIcon className="size-5" />
        </AegovLink>
        <AegovLink href={localePath('/applications')} appearance="outline" variant="neutral-max" size="lg">
          <TrayIcon className="size-5" />
          {t('nav.myApplications')}
        </AegovLink>
      </div>
    </section>
  )
}
