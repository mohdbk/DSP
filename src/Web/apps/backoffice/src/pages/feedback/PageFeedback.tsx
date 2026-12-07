import { fetchList, useLocale, useServerList, type ListQuery } from '@/shared'
import { ChatCircleTextIcon, ThumbsDownIcon, ThumbsUpIcon } from '@phosphor-icons/react'
import { useCallback } from 'react'
import { DataTable } from '@/components/app/DataTable'
import { Page, PageHeader } from '@/components/app/Page'
import { ToneBadge } from '@/components/app/StatusBadges'

interface FeedbackEntry {
  id: string
  pagePath: string
  helpful: boolean
  reason?: string | null
  comment?: string | null
  language?: string | null
  createdAt: string
}

/** "Was this page helpful?" answers from the portal (Customer Pulse): totals from the server's facets, then every answer. */
export default function PageFeedback() {
  const { t, formatNumber, formatDateTime } = useLocale()
  const fetcher = useCallback((query: ListQuery, signal: AbortSignal) => fetchList<FeedbackEntry>('/content/admin/feedback', query, signal), [])
  const list = useServerList<FeedbackEntry>(fetcher, { defaults: { sort: ['-createdAt'], facets: ['helpful', 'reason', 'pagePath', 'language'] } })
  const helpful = list.data?.facets?.helpful ?? []
  const yes = helpful.find((f) => f.value.toLowerCase() === 'true')?.count ?? 0
  const no = helpful.find((f) => f.value.toLowerCase() === 'false')?.count ?? 0
  const total = yes + no
  const share = total ? Math.round((yes / total) * 100) : 0
  const topReason = [...(list.data?.facets?.reason ?? [])].sort((a, b) => b.count - a.count)[0]

  return (
    <Page>
      <PageHeader title={t('feedback.title')} description={t('feedback.lead')} />
      <dl className="grid gap-4 sm:grid-cols-3" aria-live="polite">
        <div className="rounded-xl border bg-card p-4">
          <dt className="text-sm text-muted-foreground">{t('feedback.answers')}</dt>
          <dd className="text-2xl font-semibold tabular-nums">{formatNumber(total)}</dd>
        </div>
        <div className="rounded-xl border bg-card p-4">
          <dt className="text-sm text-muted-foreground">{t('feedback.helpfulShare')}</dt>
          <dd className="text-2xl font-semibold tabular-nums">{total ? `${formatNumber(share)}%` : '–'}</dd>
          <dd className="text-xs text-muted-foreground">{t('feedback.yesNo', { yes: formatNumber(yes), no: formatNumber(no) })}</dd>
        </div>
        <div className="rounded-xl border bg-card p-4">
          <dt className="text-sm text-muted-foreground">{t('feedback.topReason')}</dt>
          <dd className="truncate text-lg font-medium">{topReason ? t(`feedback.reason.${topReason.value}`, { defaultValue: topReason.value }) : '–'}</dd>
          {topReason && <dd className="text-xs text-muted-foreground tabular-nums">{t('feedback.times', { n: formatNumber(topReason.count) })}</dd>}
        </div>
      </dl>
      <DataTable
        id="page-feedback"
        list={list}
        caption={t('feedback.title')}
        searchLabel={t('feedback.search')}
        columns={[
          {
            id: 'helpful',
            header: t('feedback.answer'),
            cell: (f: FeedbackEntry) =>
              f.helpful ? <ToneBadge tone="green" icon={ThumbsUpIcon} label={t('feedback.yes')} /> : <ToneBadge tone="red" icon={ThumbsDownIcon} label={t('feedback.no')} />,
          },
          {
            id: 'pagePath',
            header: t('feedback.page'),
            sortable: true,
            className: 'max-w-64 truncate',
            cell: (f: FeedbackEntry) => (
              <span dir="ltr" className="font-mono text-xs" title={f.pagePath}>
                {f.pagePath}
              </span>
            ),
          },
          { id: 'reason', header: t('feedback.reasonLabel'), hideBelow: 'md', cell: (f: FeedbackEntry) => (f.reason ? t(`feedback.reason.${f.reason}`, { defaultValue: f.reason }) : <span className="text-muted-foreground">{t('common.noValue')}</span>) },
          { id: 'comment', header: t('feedback.comment'), hideBelow: 'lg', className: 'max-w-md whitespace-normal', cell: (f: FeedbackEntry) => (f.comment ? <span dir="auto">{f.comment}</span> : <span className="text-muted-foreground">{t('common.noValue')}</span>) },
          { id: 'createdAt', header: t('feedback.when'), sortable: true, hideBelow: 'md', cell: (f: FeedbackEntry) => <span className="text-xs text-muted-foreground tabular-nums">{formatDateTime(f.createdAt)}</span> },
        ]}
        rowKey={(f) => f.id}
        filters={[
          { field: 'helpful', label: t('feedback.answer'), kind: 'boolean', facet: true },
          { field: 'reason', label: t('feedback.reasonLabel'), kind: 'multiSelect', facet: true, formatValue: (v) => t(`feedback.reason.${v}`, { defaultValue: v }) },
          { field: 'pagePath', label: t('feedback.page'), kind: 'multiSelect', facet: true },
          { field: 'language', label: t('feedback.language'), kind: 'select', facet: true },
          { field: 'hasComment', label: t('feedback.hasComment'), kind: 'boolean' },
          { field: 'createdAt', label: t('feedback.when'), kind: 'dateRange' },
        ]}
        empty={{ icon: ChatCircleTextIcon, title: t('feedback.empty') }}
      />
    </Page>
  )
}
