import type { ApplicationStatus } from '@/shared'

/** Chart colour (CSS variable) per status, AEGOV palette. */
export const statusChartColor: Record<ApplicationStatus, string> = {
  Submitted: 'var(--color-techblue-500)',
  PendingPayment: 'var(--color-aegold-500)',
  UnderReview: 'var(--color-seablue-500)',
  ReturnedForCorrection: 'var(--color-purple-500)',
  Approved: 'var(--color-aegreen-500)',
  Rejected: 'var(--color-aered-500)',
  Cancelled: 'var(--color-slate-400)',
}
