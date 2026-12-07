import type { L, ProcessDefinition } from '@/shared'

export type ProcessTemplate = 'standard' | 'timed' | 'licence' | 'blank'

const outcome = (code: string, en: string, ar: string, style: 'primary' | 'secondary' | 'danger', next: string | null, requiresNote = false) => ({
  code,
  label: { en, ar },
  style,
  requiresNote,
  next,
  // Rejections and returns take their reasons from the seeded reference lists; a return lets the officer choose the parts to correct.
  ...(code === 'Reject' ? { reasonList: 'rejection-reasons', reasonsRequired: true } : {}),
  ...(code === 'ReturnForCorrection' ? { reasonList: 'correction-reasons', reasonsRequired: true, selectFields: true } : {}),
})

/**
 * Starting points for a new process. "standard" is the same flow as the platform default and docs/samples/
 * standard-approval.process.json; "licence" is the standard flow that issues a registry item on approval and tells the
 * holder; "timed" is the standard flow with deadlines (pay within 7 days and correct within 10 working days, or the
 * application is cancelled; review SLA of 3 working days); "blank" is the smallest valid process (one review task).
 */
export function processFromTemplate(template: ProcessTemplate, id: string, name: L): ProcessDefinition {
  if (template === 'timed') {
    const standard = processFromTemplate('standard', id, name)
    return {
      ...standard,
      steps: [
        ...standard.steps.map((s) =>
          s.type === 'payment'
            ? { ...s, timeout: { amount: 7, unit: 'days' as const }, onTimeout: 'cancelled' }
            : s.type === 'waitForResubmission'
              ? { ...s, timeout: { amount: 10, unit: 'workingDays' as const }, onTimeout: 'cancelled' }
              : s.type === 'task'
                ? { ...s, dueInHours: null, sla: { due: { amount: 3, unit: 'workingDays' as const }, warnBefore: { amount: 4, unit: 'workingHours' as const }, escalateTo: null } }
                : s,
        ),
        { type: 'status', id: 'cancelled', status: 'Cancelled' },
      ],
    }
  }

  if (template === 'licence') {
    const standard = processFromTemplate('standard', id, name)
    return {
      ...standard,
      steps: [
        ...standard.steps.map((s) =>
          s.type === 'task' && s.id === 'review' ? { ...s, outcomes: s.outcomes.map((o) => (o.code === 'Approve' ? { ...o, next: 'issue-licence' } : o)) } : s,
        ),
        { type: 'registry', id: 'issue-licence', action: 'issue', itemType: 'trade-licence', next: 'notify-holder' },
        {
          type: 'notification',
          id: 'notify-holder',
          notificationType: 'General',
          audience: 'representatives',
          title: { en: 'Your licence was issued', ar: 'تم إصدار الرخصة' },
          body: { en: 'The licence is now active. You can view it under My licences.', ar: 'الرخصة سارية الآن، ويمكنك عرضها في صفحة رخصي.' },
          next: 'approved',
        },
      ],
    }
  }

  if (template === 'blank') {
    return {
      format: 1,
      id,
      name,
      start: 'under-review',
      steps: [
        { type: 'status', id: 'under-review', status: 'UnderReview', next: 'review' },
        {
          type: 'task',
          id: 'review',
          title: { en: 'Review application', ar: 'مراجعة الطلب' },
          queue: 'officer',
          dueInHours: 72,
          outcomes: [outcome('Approve', 'Approve', 'موافقة', 'primary', 'approved'), outcome('Reject', 'Reject', 'رفض', 'danger', 'rejected')],
        },
        { type: 'status', id: 'approved', status: 'Approved', includeTaskNote: true },
        { type: 'status', id: 'rejected', status: 'Rejected', includeTaskNote: true },
      ],
    }
  }

  return {
    format: 1,
    id,
    name,
    start: 'fee-due',
    steps: [
      {
        type: 'condition',
        id: 'fee-due',
        label: { en: 'Fee due?', ar: 'هل توجد رسوم؟' },
        conditions: [{ fact: 'fee', operator: 'greaterThan', value: '0' }],
        match: 'all',
        then: 'pending-payment',
        else: 'under-review',
      },
      { type: 'status', id: 'pending-payment', status: 'PendingPayment', next: 'pay' },
      { type: 'payment', id: 'pay', next: 'under-review' },
      { type: 'status', id: 'under-review', status: 'UnderReview', next: 'review' },
      {
        type: 'task',
        id: 'review',
        title: { en: 'Review application', ar: 'مراجعة الطلب' },
        instructions: { en: 'Check the application data and documents, then decide.', ar: 'تحقق من بيانات الطلب والمستندات ثم اتخذ القرار.' },
        queue: 'officer',
        dueInHours: 72,
        outcomes: [
          outcome('Approve', 'Approve', 'موافقة', 'primary', 'approved'),
          outcome('Reject', 'Reject', 'رفض', 'danger', 'rejected'),
          outcome('ReturnForCorrection', 'Return for correction', 'إعادة للتعديل', 'secondary', 'returned'),
        ],
      },
      { type: 'status', id: 'approved', status: 'Approved', includeTaskNote: true },
      { type: 'status', id: 'rejected', status: 'Rejected', includeTaskNote: true },
      { type: 'status', id: 'returned', status: 'ReturnedForCorrection', includeTaskNote: true, next: 'wait-resubmission' },
      { type: 'waitForResubmission', id: 'wait-resubmission', next: 'under-review' },
    ],
  }
}
