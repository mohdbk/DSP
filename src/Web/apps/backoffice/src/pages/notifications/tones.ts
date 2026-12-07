import type { Tone } from '@/components/app/StatusBadges'
import type { NotificationTone } from './notificationTypesApi'

/** Badge tone per notification tone (AEGOV palette). */
export const toneBadge: Record<NotificationTone, Tone> = { Neutral: 'slate', Info: 'seablue', Success: 'green', Warning: 'camel', Danger: 'red' }

/** Icon circle colours per tone (light / dark), always paired with the type name. */
export const toneCircle: Record<NotificationTone, string> = {
  Neutral: 'bg-slate-100 text-slate-700 dark:bg-slate-400/15 dark:text-slate-200',
  Info: 'bg-seablue-100 text-seablue-800 dark:bg-seablue-400/15 dark:text-seablue-200',
  Success: 'bg-aegreen-100 text-aegreen-800 dark:bg-aegreen-400/15 dark:text-aegreen-200',
  Warning: 'bg-camel-100 text-camel-800 dark:bg-camel-400/15 dark:text-camel-200',
  Danger: 'bg-aered-100 text-aered-700 dark:bg-aered-400/15 dark:text-aered-200',
}
