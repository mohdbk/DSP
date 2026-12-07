import { AegovCallout } from '@aegov/designsystem-react'
import { failedRules, failedRulesOf, ruleProblem, useLocale, type SubmissionRule } from '@dsp/shared'
import { useMemo, useState } from 'react'

/**
 * The service's terms (`application.rules`): checked before the citizen moves on, and again whenever the server
 * reports them unmet. Messages are the service owner's, in the reader's language, beside the fields each rule tests
 * and listed above the form. Once a check has failed, every change re-checks so a fixed answer clears its message.
 */
export function useSubmissionRules(rules: SubmissionRule[] | null | undefined) {
  const { l } = useLocale()
  const [failed, setFailed] = useState<number[]>([])
  const problem = useMemo(() => ruleProblem(rules ?? [], failed, (m) => l(m)), [rules, failed, l])
  return {
    failed,
    problem,
    /** Checks the data; true when every rule holds. */
    check: (data: unknown) => {
      const next = failedRules(rules, data)
      setFailed(next)
      return next.length === 0
    },
    /** Re-checks after an edit, only while messages are shown. */
    recheck: (data: unknown) => {
      if (failed.length) setFailed(failedRules(rules, data))
    },
    /** Takes the server's verdict; true when the error was about the rules. */
    fromError: (error: unknown) => {
      const reported = failedRulesOf(error)
      if (!reported) return false
      setFailed(reported)
      return true
    },
  }
}

export function RulesNotMet({ messages }: { messages: string[] }) {
  const { t } = useLocale()
  if (!messages.length) return null
  return (
    <AegovCallout variant="error" className="my-6 block" role="alert">
      <p className="font-semibold">{t('apply.rulesNotMetTitle')}</p>
      <p>{t('apply.rulesNotMetLead')}</p>
      <ul className="mt-1 list-disc ps-5">
        {messages.map((m, i) => (
          <li key={i}>{m}</li>
        ))}
      </ul>
    </AegovCallout>
  )
}
