import { APPLICATION_STATUSES, backofficeApi, taskInboxApi, useAsync, useLocale } from '@/shared'
import { ArrowClockwiseIcon, CalendarCheckIcon, ClipboardTextIcon, ClockIcon, HandGrabbingIcon, HourglassMediumIcon, TrayIcon, WarningIcon, type Icon } from '@phosphor-icons/react'
import { Link, useNavigate } from 'react-router'
import { Bar, BarChart, CartesianGrid, Cell, XAxis, YAxis } from 'recharts'
import { P } from '@/access/permissions'
import { meName, useAccess } from '@/access/useAccess'
import { CardsSkeleton, Page, PageHeader } from '@/components/app/Page'
import { ProblemAlert } from '@/components/app/ProblemAlert'
import { Spinner } from '@/components/app/Spinner'
import { statusChartColor } from '@/components/app/statusColors'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { ChartContainer, ChartTooltip, ChartTooltipContent, type ChartConfig } from '@/components/ui/chart'
import { cn } from '@/lib/utils'

function Kpi({ label, value, icon: KpiIcon, href, hint, tone }: { label: string; value: string; icon: Icon; href?: string; hint?: string; tone?: 'danger' }) {
  const body = (
    <Card className={cn('h-full gap-3 py-5 motion-safe:transition-[box-shadow,border-color] motion-safe:duration-200', href && 'group-hover:border-primary/50 group-hover:shadow-md')}>
      <CardHeader className="flex flex-row items-center justify-between gap-2 px-5">
        <CardDescription className="font-medium text-foreground/80">{label}</CardDescription>
        <span className={cn('flex size-9 items-center justify-center rounded-lg', tone === 'danger' ? 'bg-destructive/10 text-destructive' : 'bg-brand-soft text-brand-soft-foreground')}>
          <KpiIcon className="size-5" aria-hidden="true" />
        </span>
      </CardHeader>
      <CardContent className="px-5">
        <p className="text-3xl font-semibold tracking-tight tabular-nums">{value}</p>
        {hint && <p className="mt-1 text-xs text-muted-foreground">{hint}</p>}
      </CardContent>
    </Card>
  )
  return href ? (
    <Link to={href} className="group rounded-xl outline-none focus-visible:ring-2 focus-visible:ring-ring focus-visible:ring-offset-2 focus-visible:ring-offset-background">
      {body}
    </Link>
  ) : (
    body
  )
}

export default function Dashboard() {
  const { t, l, formatNumber, dir } = useLocale()
  const { has, me } = useAccess()
  const navigate = useNavigate()
  const canApps = has(P.applicationsView)
  const canTasks = has(P.tasksView)
  const { data, error, loading, reload } = useAsync((signal) => backofficeApi.dashboard(signal), 'dashboard')
  const supervisor = has(P.tasksReassign)
  // The officer's own numbers: claimed by me, overdue and due today in my queues (GET /workflow/tasks/counts).
  const counts = useAsync((signal) => (canTasks ? taskInboxApi.counts(signal) : Promise.resolve(null)), 'dashboard-task-counts')
  const today = new Date().toISOString().slice(0, 10)
  const queueScope = supervisor ? 'all' : 'available'

  const total = data ? APPLICATION_STATUSES.reduce((sum, s) => sum + (data.countsByStatus[s] ?? 0), 0) : 0
  const chartData = APPLICATION_STATUSES.map((s) => ({ status: s, label: t(`status.${s}`), count: data?.countsByStatus[s] ?? 0 }))
  const chartConfig: ChartConfig = { count: { label: t('dashboard.applications') } }

  return (
    <Page>
      <PageHeader
        title={t('dashboard.title')}
        description={t('auth.welcome', { name: meName(me, l) })}
        actions={
          <>
            <Button
              variant="outline"
              disabled={loading}
              onClick={() => {
                reload()
                counts.reload()
              }}
            >
              {loading && data ? <Spinner /> : <ArrowClockwiseIcon aria-hidden="true" />}
              {t('common.refresh')}
            </Button>
            {canTasks && (
              <Button asChild>
                <Link to="/tasks">
                  <TrayIcon aria-hidden="true" />
                  {t('dashboard.openInbox')}
                </Link>
              </Button>
            )}
          </>
        }
      />
      <ProblemAlert error={error} actions={<Button size="sm" variant="outline" onClick={reload}>{t('common.retry')}</Button>} />
      {loading && !data && <CardsSkeleton />}
      {canTasks && (
        <section aria-labelledby="dash-work" className="flex flex-col gap-3">
          <h2 id="dash-work" className="text-base font-semibold">
            {t('dash2.myWork')}
          </h2>
          <div className="grid gap-4 sm:grid-cols-3">
            <Kpi label={t('dash2.claimedByMe')} value={counts.data ? formatNumber(counts.data.mine) : '–'} icon={HandGrabbingIcon} href="/tasks?scope=mine" />
            <Kpi
              label={t('dash2.overdue')}
              value={counts.data ? formatNumber(counts.data.overdue) : '–'}
              icon={WarningIcon}
              tone={counts.data && counts.data.overdue > 0 ? 'danger' : undefined}
              href={`/tasks?scope=${queueScope}&f.sla=overdue`}
            />
            <Kpi label={t('dash2.dueToday')} value={counts.data ? formatNumber(counts.data.dueToday) : '–'} icon={ClockIcon} href={`/tasks?scope=${queueScope}&f.dueAt.from=${today}&f.dueAt.to=${today}`} />
          </div>
        </section>
      )}
      {data && (
        <section aria-labelledby="dash-apps" className="flex flex-col gap-3">
          <h2 id="dash-apps" className="text-base font-semibold">
            {t('dash2.applications')}
          </h2>
          <div className="grid gap-4 sm:grid-cols-3">
            <Kpi label={t('dashboard.submittedToday')} value={formatNumber(data.submittedToday)} icon={CalendarCheckIcon} href={canApps ? `/applications?f.submittedAt.from=${today}` : undefined} />
            <Kpi label={t('dashboard.awaitingReview')} value={formatNumber(data.awaitingReview)} icon={HourglassMediumIcon} href={canApps ? '/applications?f.status=UnderReview' : undefined} />
            <Kpi label={t('dashboard.total')} value={formatNumber(total)} icon={ClipboardTextIcon} href={canApps ? '/applications' : undefined} />
          </div>
          <Card>
            <CardHeader>
              <CardTitle>
                <h3>{t('dashboard.byStatus')}</h3>
              </CardTitle>
              <CardDescription>{t('dash2.byStatusHint')}</CardDescription>
            </CardHeader>
            <CardContent>
              {/* SVG text anchors follow the CSS direction, so the chart itself is laid out LTR and mirrored with reversed / right-hand axes in RTL. */}
              <ChartContainer config={chartConfig} className="aspect-auto h-72 w-full" dir="ltr">
                <BarChart data={chartData} layout="vertical" margin={{ left: 8, right: 16 }} accessibilityLayer>
                  <CartesianGrid horizontal={false} />
                  <XAxis type="number" allowDecimals={false} reversed={dir === 'rtl'} tickFormatter={(v: number) => formatNumber(v)} />
                  <YAxis type="category" dataKey="label" width={150} tickLine={false} axisLine={false} orientation={dir === 'rtl' ? 'right' : 'left'} />
                  <ChartTooltip cursor={false} content={<ChartTooltipContent hideLabel={false} />} />
                  <Bar dataKey="count" radius={4} className={canApps ? 'cursor-pointer' : undefined} onClick={(d) => {
                    const status = (d as { payload?: { status?: string } }).payload?.status
                    if (canApps && status) void navigate(`/applications?f.status=${status}`)
                  }}>
                    {chartData.map((d) => (
                      <Cell key={d.status} fill={statusChartColor[d.status]} />
                    ))}
                  </Bar>
                </BarChart>
              </ChartContainer>
              {canApps && (
                <ul className="mt-3 flex flex-wrap gap-x-4 gap-y-1 text-sm">
                  {APPLICATION_STATUSES.map((st) => (
                    <li key={st}>
                      <Link to={`/applications?f.status=${st}`} className="underline-offset-4 hover:underline">
                        {t(`status.${st}`)} <span className="text-muted-foreground tabular-nums">{formatNumber(data.countsByStatus[st] ?? 0)}</span>
                      </Link>
                    </li>
                  ))}
                </ul>
              )}
            </CardContent>
          </Card>
        </section>
      )}
    </Page>
  )
}
