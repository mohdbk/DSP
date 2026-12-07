import type { ConditionOperator, ProcessCondition, ProcessStep, ProcessStepType, useLocale } from '@/shared'
import { conditionsOf, FAILED_PORT, FIELD_FACT, needsValue, STEP_RESULT_FACT, TASK_OUTCOME_FACT } from './processModel'
import { representativeActions, TIMED_OUT_PORT, type ProcessDuration } from '@/shared'
import { ArrowCounterClockwiseIcon, ArrowsMergeIcon, ArrowsSplitIcon, BellIcon, CertificateIcon, CreditCardIcon, FlagIcon, GitForkIcon, HourglassMediumIcon, PlugsConnectedIcon, SealCheckIcon, UserCheckIcon, type Icon } from '@phosphor-icons/react'
import type { Tone } from '@/components/app/StatusBadges'

/** Icon + colour per step type. The type name is always shown as text beside them (never colour alone). */
export const STEP_META: Record<ProcessStepType, { icon: Icon; tone: Tone; accent: string }> = {
  status: { icon: FlagIcon, tone: 'techblue', accent: 'border-s-techblue-500' },
  payment: { icon: CreditCardIcon, tone: 'camel', accent: 'border-s-camel-500' },
  task: { icon: UserCheckIcon, tone: 'gold', accent: 'border-s-aegold-500' },
  waitForResubmission: { icon: ArrowCounterClockwiseIcon, tone: 'seablue', accent: 'border-s-seablue-500' },
  notification: { icon: BellIcon, tone: 'purple', accent: 'border-s-purple-500' },
  condition: { icon: GitForkIcon, tone: 'slate', accent: 'border-s-slate-500' },
  parallel: { icon: ArrowsSplitIcon, tone: 'green', accent: 'border-s-aegreen-500' },
  join: { icon: ArrowsMergeIcon, tone: 'green', accent: 'border-s-aegreen-500' },
  registry: { icon: CertificateIcon, tone: 'camel', accent: 'border-s-camel-500' },
  wait: { icon: HourglassMediumIcon, tone: 'slate', accent: 'border-s-slate-500' },
  rest: { icon: PlugsConnectedIcon, tone: 'seablue', accent: 'border-s-seablue-500' },
  certificate: { icon: SealCheckIcon, tone: 'gold', accent: 'border-s-aegold-500' },
}

/** Offered in the Add step menu (a join is created together with its parallel step). */
export const STEP_TYPES: ProcessStepType[] = ['task', 'status', 'payment', 'condition', 'parallel', 'waitForResubmission', 'wait', 'notification', 'registry', 'rest', 'certificate']

type T = ReturnType<typeof useLocale>['t']
type Lf = ReturnType<typeof useLocale>['l']

/** "3 working days", "24 hours"… */
export function durationText(d: ProcessDuration, t: T): string {
  return t(`studio.durationAmount.${d.unit}`, { count: d.amount })
}

/** Label of a condition operator (the newer operators have their own keys). */
export function operatorLabel(op: ConditionOperator, t: T): string {
  return op === 'contains' || op === 'isSet' || op === 'isNotSet' ? t(`studioCond.operator.${op}`) : t(`studio.operator.${op}`, { defaultValue: op })
}

/** "renewal/years is greater than 1", "Outcome of review equals Approve", "Service fee is greater than 0". */
export function conditionText(c: ProcessCondition, t: T): string {
  const subject =
    c.fact === FIELD_FACT
      ? c.field || t('studioCond.noField')
      : c.fact === TASK_OUTCOME_FACT
        ? t('studioCond.outcomeOf', { step: c.step || '…' })
        : c.fact === STEP_RESULT_FACT
          ? t('studioRest.answerOf', { step: c.step || '…', path: c.field || '…' })
          : t(`studio.fact.${c.fact}`, { defaultValue: c.fact })
  return needsValue(c.operator)
    ? t('studio.summary.condition', { fact: subject, operator: operatorLabel(c.operator, t), value: c.value ?? '' })
    : `${subject} ${operatorLabel(c.operator, t)}`
}

/** One-line description of what the step does, for diagram nodes and select options. */
export function stepSummary(step: ProcessStep, t: T, l: Lf): string {
  if (step.label && l(step.label)) return l(step.label)
  switch (step.type) {
    case 'status':
      return t('studio.summary.status', { status: t(`status.${step.status}`, { defaultValue: step.status }) })
    case 'payment':
      return step.amount ? t('studio.summary.paymentAmount', { amount: step.amount, currency: step.currency ?? '' }) : t('studio.summary.payment')
    case 'task':
      return l(step.title) || t('studio.type.task')
    case 'waitForResubmission':
      return t('studio.summary.waitForResubmission')
    case 'wait':
      return t('studio.summaryWait', { duration: durationText(step.duration, t) })
    case 'notification':
      return l(step.title) || t('studio.type.notification')
    case 'registry':
      return step.action === 'issue'
        ? t('studio.registrySummary.issue', { type: step.itemType || t('studio.registryNoType') })
        : step.action === 'registerEntity'
          ? t('studioEntity.registrySummaryRegisterEntity')
          : representativeActions.includes(step.action)
            ? t(`studioReps.summary.${step.action}`)
            : t(`studio.registrySummary.${step.action}`)
    case 'certificate':
      return t('studioCert.summary', { template: step.template || '…' })
    case 'rest':
      return t('studioRest.summary', { method: (step.method ?? 'get').toUpperCase(), connector: step.connector || '…', path: step.path })
    case 'condition':
    {
      const conditions = conditionsOf(step)
      if (conditions.length === 0) return t('studioCond.noConditions')
      const first = conditionText(conditions[0], t)
      return conditions.length === 1 ? first : t(`studioCond.summaryMore.${step.match === 'any' ? 'any' : 'all'}`, { first, count: conditions.length - 1 })
    }
    case 'parallel':
      return t('studio.summary.parallel', { count: step.branches.length })
    case 'join':
      return step.mode === 'vote'
        ? t('studio.summary.joinVote', { required: step.required ?? t('studio.allBranches') })
        : step.mode === 'count'
          ? t('studio.summary.joinCount', { count: step.count ?? 0 })
          : t(`studio.summary.join_${step.mode}`)
  }
}

/** Label of an exit port: the outcome label for tasks, Yes/No for conditions, nothing for single exits. */
export function portLabel(step: ProcessStep, port: string, t: T, l: Lf): string | undefined {
  if (port === TIMED_OUT_PORT) return t('studio.timedOutPort')
  if (step.type === 'rest') return port === FAILED_PORT ? t('studioRest.failedPort') : t('studioRest.donePort')
  if (step.type === 'task') {
    const outcome = step.outcomes.find((o) => o.code === port)
    return (outcome && l(outcome.label)) || port
  }
  if (step.type === 'condition') return port === 'True' ? t('studio.yes') : t('studio.no')
  if (step.type === 'parallel') {
    const branch = step.branches.find((b) => b.id === port)
    return (branch?.label && l(branch.label)) || port
  }
  if (step.type === 'join' && step.mode === 'vote') return port === 'Approved' ? t('studio.joinApproved') : t('studio.joinRejected')
  return undefined
}
