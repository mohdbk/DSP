import { AegovButton, AegovFormField, AegovLabel, AegovRadio, AegovRadioGroup, AegovTextarea } from '@aegov/designsystem-react'
import { feedbackApi, useLocale, type PageFeedbackReason } from '@dsp/shared'
import { ChatDotsIcon, PageContainer, SuccessIcon, ThumbsDownIcon, ThumbsUpIcon, WarningIcon } from '@dsp/ui'
import { useEffect, useRef, useState } from 'react'
import { useLocation } from 'react-router'

const REASONS: PageFeedbackReason[] = ['NotFound', 'HardToUnderstand', 'TechnicalProblem', 'Other']

type Step = 'ask' | 'why' | 'thanks'

/**
 * "Was this page helpful?" (Customer Pulse). Answers are stored by the platform; a "No" asks what went wrong, with an
 * optional comment. Never asks again on the same page in the same visit.
 */
export function PageFeedback() {
  const { t, lang } = useLocale()
  const { pathname } = useLocation()
  const [state, setState] = useState<{ path: string; step: Step }>({ path: pathname, step: 'ask' })
  const [reason, setReason] = useState<PageFeedbackReason>()
  const [comment, setComment] = useState('')
  const [sending, setSending] = useState(false)
  const [failed, setFailed] = useState(false)
  const focusRef = useRef<HTMLElement>(null)
  const step = state.path === pathname ? state.step : 'ask'

  // Move focus to what appeared so keyboard and screen-reader users follow the conversation.
  useEffect(() => {
    if (step !== 'ask') focusRef.current?.focus()
  }, [step])

  const send = async (helpful: boolean) => {
    setSending(true)
    setFailed(false)
    try {
      await feedbackApi.send({ pagePath: pathname, helpful, reason: helpful ? undefined : reason, comment: helpful ? undefined : comment.trim() || undefined, language: lang })
      setState({ path: pathname, step: 'thanks' })
    } catch {
      setFailed(true)
    } finally {
      setSending(false)
    }
  }

  return (
    <section aria-label={t('feedback.question')} className="border-t border-aeblack-100 bg-whitely-50 print:hidden">
      <PageContainer className="flex min-h-20 flex-col gap-4 py-5">
        <div aria-live="polite">
          {step === 'thanks' && (
            <p ref={focusRef as never} tabIndex={-1} className="flex items-center gap-2.5 font-medium text-aeblack-800 outline-none swap-in">
              <SuccessIcon weight="fill" aria-hidden="true" className="size-6 text-success motion-safe:animate-pop" />
              {t('feedback.thanks')}
            </p>
          )}
          {step === 'ask' && (
            <div className="flex flex-wrap items-center gap-3">
              <p className="flex items-center gap-2.5 font-medium text-aeblack-800">
                <ChatDotsIcon aria-hidden="true" className="size-6 text-primary-700" />
                {t('feedback.question')}
              </p>
              <div className="flex gap-2">
                <AegovButton appearance="outline" variant="primary" isLoading={sending} onAegovButtonClick={() => void send(true)}>
                  {/* Thumbs are never mirrored in RTL. */}
                  <ThumbsUpIcon aria-hidden="true" className="size-5" />
                  {t('feedback.yes')}
                </AegovButton>
                <AegovButton appearance="outline" variant="primary" isDisabled={sending} onAegovButtonClick={() => setState({ path: pathname, step: 'why' })}>
                  <ThumbsDownIcon aria-hidden="true" className="size-5" />
                  {t('feedback.no')}
                </AegovButton>
              </div>
            </div>
          )}
          {step === 'why' && (
            <form
              className="flex max-w-xl flex-col gap-4"
              onSubmit={(e) => {
                e.preventDefault()
                void send(false)
              }}
            >
              <h2 ref={focusRef as never} tabIndex={-1} className="text-base font-semibold text-aeblack-800 outline-none">
                {t('feedback.whyTitle')}
              </h2>
              <AegovRadioGroup name="feedback-reason" label={t('feedback.whyLabel')} onAegovRadioGroupChange={(e) => setReason(String(e.detail.value) as PageFeedbackReason)}>
                {REASONS.map((r) => (
                  <AegovRadio key={r} value={r} label={t(`feedback.reason.${r}`)} isChecked={reason === r} />
                ))}
              </AegovRadioGroup>
              <AegovFormField fieldId="feedback-comment" hint={t('feedback.commentHint')}>
                <AegovLabel htmlFor="feedback-comment">
                  {t('feedback.commentLabel')} <span className="font-normal text-aeblack-500">{t('common.optional')}</span>
                </AegovLabel>
                <AegovTextarea fieldId="feedback-comment" maxlength={1000} value={comment} onAegovTextareaChange={(e) => setComment(e.detail.value)} />
              </AegovFormField>
              {failed && (
                <p className="flex items-center gap-2 text-sm text-aeblack-800" role="alert">
                  <WarningIcon className="size-4" />
                  {t('feedback.failed')}
                </p>
              )}
              <div className="flex flex-wrap gap-3">
                <AegovButton type="submit" isLoading={sending}>
                  {t('feedback.send')}
                </AegovButton>
                <AegovButton appearance="link" variant="neutral-max" isDisabled={sending} onAegovButtonClick={() => setState({ path: pathname, step: 'ask' })}>
                  {t('common.cancel')}
                </AegovButton>
              </div>
            </form>
          )}
        </div>
      </PageContainer>
    </section>
  )
}
