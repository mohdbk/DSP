import {
  backofficeApi,
  documentsApi,
  formatEmiratesId,
  paymentsApi,
  tasksApi,
  useAsync,
  useLocale,
  type BackofficeApplicationDetail,
  type DocumentInfo,
  type HumanTask,
  type PagedResult,
  type Payment,
  type TaskOutcome,
} from '@/shared'
import { ArrowClockwiseIcon, ArrowLeftIcon, CheckCircleIcon, CreditCardIcon, FileDashedIcon, FolderOpenIcon, LightningIcon, UserIcon } from '@phosphor-icons/react'
import { useState } from 'react'
import { Link, useParams, useSearchParams } from 'react-router'
import { P } from '@/access/permissions'
import { useAccess } from '@/access/useAccess'
import { ApplicationDataView } from '@/components/app/ApplicationData'
import { DocumentsList, StatusTimeline } from '@/components/app/ApplicationParts'
import { useActorLabel } from '@/components/app/actors'
import { DescriptionList, DetailSkeleton, EmptyState, Page, PageHeader } from '@/components/app/Page'
import { Accordion, AccordionContent, AccordionItem, AccordionTrigger } from '@/components/ui/accordion'
import { ProblemAlert } from '@/components/app/ProblemAlert'
import { Spinner } from '@/components/app/Spinner'
import { PaymentStatusBadge, StatusBadge, TaskStatusBadge } from '@/components/app/StatusBadges'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { Tabs, TabsContent, TabsList, TabsTrigger } from '@/components/ui/tabs'
import { useCrumbLabel } from '@/layout/crumbs-context'
import { TaskOutcomes } from '../tasks/CompleteTaskDialog'
import { DueBadge } from '../tasks/DueBadge'
import { TaskHistory } from '../tasks/TaskHistory'
import { CertificatesCard } from '../certificates/CertificatesCard'
import { TaskTable } from '../tasks/TaskTable'
import { useClaimNext } from '../tasks/TaskInbox'

/** Registry context of an application (set when the citizen applied for an organisation, or about an item they hold). */
interface RegistryContext {
  onBehalfOf?: { organizationId: string; version: number; name: Record<string, string> } | null
  subjectItem?: { itemId: string; number: string; typeCode: string } | null
}

interface Bundle {
  app: BackofficeApplicationDetail
  documents: DocumentInfo[] | null
  payment: Payment | null
  tasks: PagedResult<HumanTask> | null
}

/** The task the current user can act on now (claimed by them), shown with its outcome buttons. */
function ActiveTaskCard({ task, onChanged }: { task: HumanTask; onChanged: (outcome?: TaskOutcome) => void }) {
  const { l } = useLocale()
  const [now] = useState(() => Date.now())
  return (
    <Card className="border-primary/40 bg-brand-soft/60 dark:bg-brand-soft">
      <CardHeader>
        <CardTitle className="flex flex-wrap items-center gap-2">
          <h2>{l(task.title)}</h2>
          <TaskStatusBadge status={task.status} />
          <DueBadge task={task} now={now} />
        </CardTitle>
        {task.instructions && l(task.instructions) && <CardDescription>{l(task.instructions)}</CardDescription>}
      </CardHeader>
      <CardContent>
        <TaskOutcomes task={task} onCompleted={onChanged} size="default" />
      </CardContent>
    </Card>
  )
}

/** After a decision: what happened, and the officer's next move (claim the next task, or back to the inbox). */
function DecisionDone({ outcome, reference }: { outcome: string; reference: string }) {
  const { t } = useLocale()
  const [params] = useSearchParams()
  const fromInbox = params.get('from') === 'tasks'
  const back = params.get('back') ?? ''
  const inbox = `/tasks${back.startsWith('?') ? back : ''}`
  const { claimNext, busy } = useClaimNext()
  return (
    <Card className="border-success/40 bg-success/5" role="status">
      <CardHeader>
        <CardTitle className="flex items-center gap-2">
          <CheckCircleIcon weight="fill" className="size-5 text-success" aria-hidden="true" />
          <h2>{t('inbox.doneTitle')}</h2>
        </CardTitle>
        <CardDescription>{t('inbox.doneBody', { outcome, ref: reference })}</CardDescription>
      </CardHeader>
      <CardContent className="flex flex-wrap gap-2">
        <Button onClick={() => void claimNext(fromInbox ? back || '?scope=mine' : '?scope=mine')} disabled={busy}>
          {busy ? <Spinner /> : <LightningIcon aria-hidden="true" />}
          {t('inbox.nextTask')}
        </Button>
        <Button variant="outline" asChild>
          <Link to={fromInbox ? inbox : '/tasks'}>
            <ArrowLeftIcon className="rtl:-scale-x-100" aria-hidden="true" />
            {t('inbox.backToInbox')}
          </Link>
        </Button>
      </CardContent>
    </Card>
  )
}

export default function ApplicationReview() {
  const { id = '' } = useParams()
  const [done, setDone] = useState<{ id: string; outcome: string }>()
  const { t, l, formatDateTime, formatMoney, formatNumber } = useLocale()
  const { has, me } = useAccess()

  const { data, error, loading, reload } = useAsync(async (signal): Promise<Bundle> => {
    const app = await backofficeApi.application(id, signal)
    const [documents, payment, tasks] = await Promise.all([
      has(P.documentsView) ? documentsApi.byApplication(id, signal).catch(() => null) : Promise.resolve(null),
      has(P.paymentsView) && app.paymentStatus !== 'NotRequired' ? paymentsApi.byApplication(id, signal).catch(() => null) : Promise.resolve(null),
      has(P.tasksView) ? tasksApi.list({ scope: 'all', applicationId: id, pageSize: 50 }, signal).catch(() => null) : Promise.resolve(null),
    ])
    return { app, documents, payment, tasks }
  }, id)

  const app = data?.app
  useCrumbLabel(app?.referenceNumber)
  const actor = useActorLabel(app ? { [app.applicant.userId]: l(app.applicant.name) } : {})
  const registryRows = ({ onBehalfOf, subjectItem }: RegistryContext) => [
    {
      term: t('apps.onBehalfOf'),
      value: onBehalfOf ? (
        <Link to={`/registry/entities/${onBehalfOf.organizationId}`} className="text-primary underline-offset-4 hover:underline">
          {l(onBehalfOf.name) || onBehalfOf.organizationId}
          <span className="ms-1 text-xs text-muted-foreground">({t('registry.orgVersion', { v: formatNumber(onBehalfOf.version) })})</span>
        </Link>
      ) : (
        t('apps.onBehalfOfSelf')
      ),
    },
    ...(subjectItem
      ? [
          {
            term: t('apps.subjectItem'),
            value: (
              <Link to={`/registry/items/${subjectItem.itemId}`} className="font-mono text-xs text-primary underline-offset-4 hover:underline" dir="ltr">
                {subjectItem.number || subjectItem.itemId}
              </Link>
            ),
          },
        ]
      : []),
  ]
  const openTasks = (data?.tasks?.items ?? []).filter((x) => x.status === 'Open' || x.status === 'Claimed')
  const myTask = has(P.tasksWork) ? openTasks.find((x) => x.status === 'Claimed' && x.assigneeId === me.userId) : undefined
  // The task the user is working on is shown in the decision card; the table lists the others (claim / reassignment view).
  const otherTasks = openTasks.filter((x) => x !== myTask)

  if (loading && !data)
    return (
      <Page>
        <DetailSkeleton />
      </Page>
    )

  return (
    <Page>
      <ProblemAlert error={error} actions={<Button size="sm" variant="outline" onClick={reload}>{t('common.retry')}</Button>} />
      {app && data && (
        <>
          <PageHeader
            title={
              <>
                {t('apps.detailTitlePrefix')} <span dir="ltr">{app.referenceNumber}</span>
              </>
            }
            description={`${l(app.serviceName)} · ${t('apps.serviceVersion', { v: formatNumber(app.serviceVersion) })}`}
            meta={
              <div className="flex flex-wrap items-center gap-2 pt-1">
                <StatusBadge status={app.status} name={app.statusName} />
                {app.applicantStatusName && l(app.applicantStatusName) && (
                  <span className="text-xs text-muted-foreground">{t('apps.applicantSees', { name: l(app.applicantStatusName) })}</span>
                )}
                <span className="inline-flex items-center gap-1.5 text-xs text-muted-foreground">
                  {t('apps2.paymentLabel')}
                  <PaymentStatusBadge status={app.paymentStatus} />
                </span>
                <span className="text-xs text-muted-foreground">{t('apps.updatedAt', { at: formatDateTime(app.updatedAt) })}</span>
              </div>
            }
            actions={
              <Button variant="outline" disabled={loading} onClick={reload}>
                {loading ? <Spinner /> : <ArrowClockwiseIcon aria-hidden="true" />}
                {t('common.refresh')}
              </Button>
            }
          />

          {done?.id === id && !myTask && <DecisionDone outcome={done.outcome} reference={app.referenceNumber} />}
          {myTask && (
            <ActiveTaskCard
              task={myTask}
              onChanged={(outcome) => {
                if (outcome) setDone({ id, outcome: l(outcome.label) })
                reload()
              }}
            />
          )}

          {otherTasks.length > 0 && (
            <section aria-labelledby="open-tasks" className="flex flex-col gap-3">
              <h2 id="open-tasks" className="text-base font-semibold">
                {myTask ? t('apps2.otherTasks') : t('tasks.openTasks')}
              </h2>
              <TaskTable tasks={otherTasks} onChanged={reload} hideApplicationLink caption={myTask ? t('apps2.otherTasks') : t('tasks.openTasks')} />
            </section>
          )}

          <div className="grid items-start gap-6 lg:grid-cols-5">
            {/* data side */}
            <div className="flex min-w-0 flex-col gap-6 lg:col-span-3">
              <Card>
                <CardHeader>
                  <CardTitle className="flex items-center gap-2">
                    <UserIcon className="size-5 text-primary" aria-hidden="true" />
                    <h2>{t('apps.applicantInfo')}</h2>
                  </CardTitle>
                </CardHeader>
                <CardContent>
                  <DescriptionList
                    items={[
                      { term: t('apps.name'), value: l(app.applicant.name) || t('common.noValue') },
                      { term: t('apps.emiratesId'), value: <span dir="ltr">{formatEmiratesId(app.applicant.emiratesId) ?? t('common.noValue')}</span> },
                      { term: t('apps.email'), value: app.applicant.email ? <span dir="ltr">{app.applicant.email}</span> : t('common.noValue') },
                      { term: t('apps.submitted'), value: formatDateTime(app.submittedAt) },
                      ...registryRows(app as RegistryContext),
                    ]}
                  />
                </CardContent>
              </Card>
              <Card>
                <CardHeader>
                  <CardTitle className="flex items-center gap-2">
                    <FileDashedIcon className="size-5 text-primary" aria-hidden="true" />
                    <h2>{t('apps.data')}</h2>
                  </CardTitle>
                  <CardDescription>{t('apps.dataHint', { v: formatNumber(app.serviceVersion) })}</CardDescription>
                </CardHeader>
                <CardContent>
                  <ApplicationDataView form={app.form} data={app.data} />
                </CardContent>
              </Card>
            </div>

            {/* documents / payment / history side */}
            <Card className="min-w-0 lg:sticky lg:top-20 lg:col-span-2">
              <CardContent>
                <Tabs defaultValue={data.documents ? 'documents' : 'history'}>
                  <TabsList className="w-full">
                    {data.documents && (
                      <TabsTrigger value="documents">
                        {t('apps.documents')}
                        <Badge variant="secondary" className="ms-1">
                          {formatNumber(data.documents.length)}
                        </Badge>
                      </TabsTrigger>
                    )}
                    <TabsTrigger value="payment">
                      {t('apps.paymentTitle')}
                    </TabsTrigger>
                    <TabsTrigger value="history">
                      {t('apps.history')}
                    </TabsTrigger>
                  </TabsList>
                  {data.documents && (
                    <TabsContent value="documents" className="pt-4">
                      {data.documents.length === 0 ? <EmptyState icon={FolderOpenIcon} title={t('apps.noDocuments')} /> : <DocumentsList documents={data.documents} />}
                    </TabsContent>
                  )}
                  <TabsContent value="payment" className="pt-4">
                    {app.paymentStatus === 'NotRequired' ? (
                      <EmptyState icon={CreditCardIcon} title={t('apps.noPayment')} />
                    ) : (
                      <DescriptionList
                        columns={1}
                        items={[
                          { term: t('apps.payment'), value: <PaymentStatusBadge status={data.payment?.status ?? app.paymentStatus} /> },
                          ...(data.payment ? [{ term: t('apps.amount'), value: formatMoney(data.payment.amount, data.payment.currency) }] : app.amountDue ? [{ term: t('apps.amount'), value: formatMoney(app.amountDue, app.currency) }] : []),
                          ...(data.payment?.paidAt ? [{ term: t('apps.paidAt'), value: formatDateTime(data.payment.paidAt) }] : []),
                          ...(data.payment?.transactionReference ? [{ term: t('apps.transaction'), value: <span dir="ltr">{data.payment.transactionReference}</span> }] : []),
                        ]}
                      />
                    )}
                  </TabsContent>
                  <TabsContent value="history" className="pt-4">
                    <StatusTimeline history={app.history} showChangedBy actorLabel={actor} />
                    {app.workflowInstanceId && (
                      <Accordion type="single" collapsible className="mt-4">
                        <AccordionItem value="tech" className="border-b-0">
                          <AccordionTrigger className="py-2 text-xs text-muted-foreground">{t('tech.details')}</AccordionTrigger>
                          <AccordionContent>
                            <DescriptionList
                              columns={1}
                              items={[
                                { term: t('tech.workflowInstance'), value: <span dir="ltr" className="font-mono text-xs">{app.workflowInstanceId}</span> },
                                { term: t('apps.applicantId'), value: <span dir="ltr" className="font-mono text-xs">{app.applicant.userId}</span> },
                              ]}
                            />
                          </AccordionContent>
                        </AccordionItem>
                      </Accordion>
                    )}
                  </TabsContent>
                </Tabs>
              </CardContent>
            </Card>
          </div>

          <CertificatesCard applicationId={id} />
          {data?.tasks && <TaskHistory tasks={data.tasks.items} people={{ [app.applicant.userId]: l(app.applicant.name) }} />}
        </>
      )}
    </Page>
  )
}
