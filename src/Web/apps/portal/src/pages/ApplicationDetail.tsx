import { AegovAccordion, AegovAccordionItem, AegovBreadcrumbs, AegovBreadcrumbsItem, AegovButton, AegovCallout, AegovLink, AegovModal, AegovTimeline, AegovTimelineStep } from '@aegov/designsystem-react'
import {
  ApplicationDataView,
  DocumentsList,
  FINAL_STATUSES,
  isEntityRegistrationData,
  PaymentStatusBadge,
  ProblemAlert,
  StatusBadge,
  StatusTimeline,
  applicationsApi,
  displayName,
  formParts,
  paymentsApi,
  useAsync,
  useLocale,
  usePageTitle,
  useToast,
  type ApplicationDetail as Detail,
  type ApplicationStatus,
  type DecisionReason,
  type DocumentInfo,
  type Payment, localePath } from '@dsp/shared'
import { ActionCard, ArrowEndIcon, Fact, FactGrid, InlineEmpty, Panel, CalendarIcon, CheckIcon, ClockIcon, CloseIcon, CoinsIcon, CreditCardIcon, DescriptionList, EditIcon, FileIcon, FileTextIcon, InfoIcon, ListChecksIcon, PageContainer, PhoneIcon, ProhibitIcon, QuestionIcon, RefreshIcon, SkeletonDetail, WarningIcon, cn } from '@dsp/ui'
import { useEffect, useState } from 'react'
import { useAuth } from 'react-oidc-context'
import { useParams } from 'react-router'
import { EntityRegistrationSummary } from '../components/EntityRegistrationSummary'
import { PaymentReceipt, PaymentReview } from '../components/PaymentReview'
import { LoadProblem } from '../components/LoadProblem'
import { allApplicationDocuments } from '../lib/accountLists'

interface Bundle {
  app: Detail
  documents: DocumentInfo[]
  payment: Payment | null
}

type StepState = 'completed' | 'active' | 'pending'
interface Step {
  key: string
  label: string
  state: StepState
  description?: string
  icon?: 'check' | 'clock' | 'warning' | 'close'
}

const POLL_MS = 2500
const MAX_POLLS = 8

async function load(id: string, signal: AbortSignal): Promise<Bundle> {
  const [app, documents] = await Promise.all([applicationsApi.get(id, signal), allApplicationDocuments(id, signal)])
  const payment = app.paymentId ? await paymentsApi.byApplication(id, signal).catch(() => null) : null
  return { app, documents, payment }
}

export default function ApplicationDetail() {
  const { id = '' } = useParams()
  const { t, l, formatDate, formatDateTime, money, tNode } = useLocale()
  const { data, error, loading, reload } = useAsync((signal) => load(id, signal), id)
  const [polls, setPolls] = useState(0)
  const [busy, setBusy] = useState<'pay' | 'cancel'>()
  const [actionError, setActionError] = useState<unknown>()
  const [paid, setPaid] = useState(false)
  const [confirmCancel, setConfirmCancel] = useState(false)
  const [reviewPayment, setReviewPayment] = useState(false)
  const { user } = useAuth()
  const { lang } = useLocale()
  const toast = useToast()

  const app = data?.app
  usePageTitle(app ? `${l(app.serviceName)} (${app.referenceNumber})` : undefined)
  // Phones: the bottom bar repeats the owed action only while its card is off screen (one gold button in view).
  const [actionInView, setActionInView] = useState(false)
  useEffect(() => {
    const target = document.getElementById('owed-action')
    if (!target || !('IntersectionObserver' in window)) return
    const io = new IntersectionObserver(([e]) => setActionInView(e.isIntersecting), { rootMargin: '0px 0px -80px 0px' })
    io.observe(target)
    return () => io.disconnect()
  }, [data])
  // The workflow creates the payment asynchronously: poll briefly while a fee is due but no paymentId exists.
  const awaitingPayment = !!app && !app.paymentId && (app.status === 'PendingPayment' || app.paymentStatus === 'Pending') && !FINAL_STATUSES.has(app.status)
  useEffect(() => {
    if (!awaitingPayment || loading || polls >= MAX_POLLS) return
    const timer = window.setTimeout(() => {
      setPolls((p) => p + 1)
      reload()
    }, POLL_MS)
    return () => window.clearTimeout(timer)
  }, [awaitingPayment, loading, polls, reload])

  const pay = async () => {
    if (!app?.paymentId) return
    setBusy('pay')
    setActionError(undefined)
    try {
      await paymentsApi.pay(app.paymentId)
      setReviewPayment(false)
      setPaid(true)
      toast.success(t('details.paymentSuccess'))
      reload()
    } catch (err) {
      setActionError(err)
    } finally {
      setBusy(undefined)
    }
  }

  const cancel = async () => {
    if (!app) return
    setBusy('cancel')
    setActionError(undefined)
    try {
      await applicationsApi.cancel(app.id)
      toast.success(t('details.cancelled'))
      reload()
    } catch (err) {
      setActionError(err)
    } finally {
      setConfirmCancel(false)
      setBusy(undefined)
    }
  }

  // Organisation applications: every representative can follow them; only those authorised for the service can act.
  const canManage = app?.canManage !== false
  const canCancel = !!app && canManage && !FINAL_STATUSES.has(app.status)
  const amount = data?.payment?.amount ?? app?.amountDue
  const currency = data?.payment?.currency || app?.currency || undefined // none: the default currency
  const mustPay = !!app && app.paymentStatus === 'Pending' && canManage && !FINAL_STATUSES.has(app.status)
  const mustCorrect = !!app && app.status === 'ReturnedForCorrection' && canManage

  /** Progress derived from the status lifecycle and the real history: nothing is estimated or invented. */
  const steps = (a: Detail, payment: Payment | null): Step[] => {
    const at = (s: ApplicationStatus) => [...a.history].reverse().find((h) => h.status === s)?.at
    const decided = a.status === 'Approved' || a.status === 'Rejected'
    // Step descriptions are plain text inside the AEGOV component (no slot): no amounts there, as the Dirham sign could not
    // be sized to the numerals (CBUAE guideline). The amount is on the fee card and in the payment callout.
    const list: Step[] = [{ key: 'submitted', label: t('track.stepSubmitted'), state: 'completed', icon: 'check', description: formatDate(a.submittedAt) }]
    const payDue = a.paymentStatus === 'Pending' && !FINAL_STATUSES.has(a.status)
    if (a.paymentStatus !== 'NotRequired') {
      list.push(
        a.paymentStatus === 'Paid'
          ? { key: 'payment', label: t('track.stepPayment'), state: 'completed', icon: 'check', description: payment?.paidAt ? t('track.paidOn', { date: formatDate(payment.paidAt) }) : undefined }
          : payDue
            ? { key: 'payment', label: t('track.stepPayment'), state: 'active', icon: 'clock', description: amount ? t('track.payToContinue') : t('details.paymentPreparing') }
            : { key: 'payment', label: t('track.stepPayment'), state: 'pending' },
      )
    }
    const reviewStarted = at('UnderReview')
    if (decided) list.push({ key: 'review', label: t('track.stepReview'), state: 'completed', icon: 'check', description: reviewStarted ? formatDate(reviewStarted) : undefined })
    else if (a.status === 'ReturnedForCorrection') list.push({ key: 'review', label: t('track.stepReview'), state: 'active', icon: 'warning', description: t('track.correctionNeeded') })
    else if (a.status === 'UnderReview' || (a.status === 'Submitted' && !payDue)) list.push({ key: 'review', label: t('track.stepReview'), state: 'active', icon: 'clock', description: t('track.withOfficer') })
    else list.push({ key: 'review', label: t('track.stepReview'), state: 'pending' })
    if (a.status === 'Approved') list.push({ key: 'decision', label: t('track.approved'), state: 'completed', icon: 'check', description: formatDate(at('Approved') ?? a.updatedAt) })
    else if (a.status === 'Rejected') list.push({ key: 'decision', label: t('track.notApproved'), state: 'completed', icon: 'close', description: formatDate(at('Rejected') ?? a.updatedAt) })
    else if (a.status === 'Cancelled') list.push({ key: 'decision', label: t('track.cancelled'), state: 'completed', icon: 'close', description: formatDate(at('Cancelled') ?? a.updatedAt) })
    else list.push({ key: 'decision', label: t('track.stepDecision'), state: 'pending', description: t('track.decisionNote') })
    return list
  }

  const nextStep = (a: Detail): string => {
    if (a.status === 'Submitted' && a.paymentStatus === 'Pending') return t('track.next.PendingPayment')
    return t(`track.next.${a.status}`)
  }

  return (
    <main id="main-content" className={cn('pb-20', (mustPay || mustCorrect) && 'pb-32 lg:pb-20')}>
      <div>
        <PageContainer className="pt-5 pb-6">
          <AegovBreadcrumbs key={app?.id ?? '-'} separator="chevron">
            <AegovBreadcrumbsItem href={localePath('/')}>{t('nav.home')}</AegovBreadcrumbsItem>
            <AegovBreadcrumbsItem href={localePath('/applications')}>{t('nav.myApplications')}</AegovBreadcrumbsItem>
            {app && <AegovBreadcrumbsItem>{app.referenceNumber}</AegovBreadcrumbsItem>}
          </AegovBreadcrumbs>
          {app && (
            <header className="enter mt-6 flex flex-wrap items-end justify-between gap-6">
              <div className="min-w-0 max-w-3xl">
                <p className="flex flex-wrap items-center gap-x-3 gap-y-2 text-aeblack-600">
                  <StatusBadge status={app.status} name={app.statusName} />
                  <span>
                    {t('track.reference')} <bdi dir="ltr" className="font-medium text-aeblack-800 tabular-nums">{app.referenceNumber}</bdi>
                  </span>
                  <span aria-hidden="true" className="max-sm:hidden">·</span>
                  <span>{t('track.submittedOn', { date: formatDate(app.submittedAt) })}</span>
                </p>
                <h1 className="mt-3 text-h4 leading-tight font-bold tracking-tight text-balance text-aeblack-800 sm:text-h3">{l(app.serviceName)}</h1>
                {app.onBehalfOf && <p className="mt-2 text-aeblack-600">{t('registryX.onBehalfOf', { name: l(app.onBehalfOf.name) })}</p>}
              </div>
              <AegovButton appearance="outline" variant="primary" size="sm" isLoading={loading} onAegovButtonClick={reload}>
                <RefreshIcon className="size-4" />
                {t('common.refresh')}
              </AegovButton>
            </header>
          )}
        </PageContainer>
      </div>

      <PageContainer>
        {loading && !data && <SkeletonDetail />}
        {!!error && (
          <div>
            <LoadProblem error={error} reload={reload} notFoundTitle={t('details.notFoundTitle')} backHref={'/applications'} backLabel={t('nav.myApplications')} />
          </div>
        )}

        {app && data && (
          <>
            <FactGrid>
              <Fact label={t('track.nextStep')} icon={mustPay || mustCorrect ? WarningIcon : ArrowEndIcon} tone={mustPay || mustCorrect ? 'action' : undefined}>{nextStep(app)}</Fact>
              <Fact label={t('track.fee')} icon={CoinsIcon} valueKey={app.paymentStatus}>
                {app.paymentStatus === 'NotRequired' ? (
                  t('track.noFee')
                ) : (
                  <>
                    {amount ? money(amount, currency) : '—'}
                    <span className="ms-2 align-middle text-sm font-normal text-aeblack-500">{t(`paymentStatus.${app.paymentStatus}`, { defaultValue: app.paymentStatus })}</span>
                  </>
                )}
              </Fact>
              <Fact label={t('applications.updated')} icon={CalendarIcon}>{formatDate(app.updatedAt)}</Fact>
            </FactGrid>

            <ProblemAlert error={actionError} />

            <div className="mt-6 empty:hidden">
            {/* The one action the citizen owes, stated once here (phones also get it in the bottom bar). */}
            {mustPay && (
              <ActionCard
                key="pay"
                icon={CreditCardIcon}
                title={t('track.payTitle')}
                action={
                  app.paymentId ? (
                    <AegovButton size="lg" onAegovButtonClick={() => setReviewPayment(true)}>
                      <CreditCardIcon className="size-5" />
                      {t('payReview.reviewAndPay')}
                    </AegovButton>
                  ) : undefined
                }
              >
                <p>{amount && app.paymentId ? tNode('track.payText', { amount: money(amount, currency) }) : t('details.paymentPreparing')}</p>
              </ActionCard>
            )}
            {app.status === 'ReturnedForCorrection' && (
              <ActionCard
                key="correct"
                icon={EditIcon}
                title={t('details.correctionRequired')}
                action={
                  canManage ? (
                    <AegovLink href={localePath(`/applications/${app.id}/correct`)} appearance="solid" variant="primary" size="lg">
                      <EditIcon className="size-5" />
                      {t('details.correctAndResubmit')}
                    </AegovLink>
                  ) : undefined
                }
              >
                <DecisionDetails reasons={app.actionRequired?.reasons} note={app.actionRequired?.note ?? app.history.at(-1)?.note} />
                {!!app.actionRequired?.fields?.length && (
                  <p className="mt-2">
                    <span className="font-semibold">{t('details.partsToCorrect')}</span>{' '}
                    {formParts(app.form.schema, lang, (k) => t(`formParts.${k}`, { defaultValue: '' }) || undefined)
                      .filter((p) => app.actionRequired?.fields?.includes(p.key))
                      .map((p) => p.title)
                      .join(t('common.listSeparator', { defaultValue: ', ' }))}
                  </p>
                )}
                {!canManage && <p className="mt-2">{t('registryX.notAuthorisedToAct')}</p>}
              </ActionCard>
            )}
            {app.status === 'Approved' && (
              <AegovCallout key="approved" variant="success" className="block">
                <p className="font-semibold">{t('details.approvedTitle')}</p>
                <p>{app.history.at(-1)?.note || t('details.approvedText')}</p>
              </AegovCallout>
            )}
            {app.status === 'Rejected' && (
              <AegovCallout key="rejected" variant="error" className="block">
                <p className="font-semibold">{t('details.rejectedTitle')}</p>
                <DecisionDetails reasons={app.history.at(-1)?.reasons} note={app.history.at(-1)?.note} />
                <p className="mt-1">{t('details.rejectedText')}</p>
              </AegovCallout>
            )}
            </div>

            <div className="stagger-children mt-6 grid grid-cols-1 gap-6 lg:grid-cols-3">
              <div className="flex min-w-0 flex-col gap-6 lg:col-span-2">
                <Panel title={t('track.progress')} id="progress" icon={ListChecksIcon}>
                  <AegovTimeline key={`${app.status}-${app.paymentStatus}`} orientation="vertical">
                    {steps(app, data.payment).map((s, i) => (
                      <AegovTimelineStep key={s.key} status={s.state} description={s.description}>
                        <span slot="icon" aria-hidden="true">
                          {s.icon === 'check' ? <CheckIcon className="size-4" /> : s.icon === 'clock' ? <ClockIcon className="size-4" /> : s.icon === 'warning' ? <WarningIcon className="size-4" /> : s.icon === 'close' ? <CloseIcon className="size-4" /> : <span className="text-sm font-bold tabular-nums">{i + 1}</span>}
                        </span>
                        {s.label}
                      </AegovTimelineStep>
                    ))}
                  </AegovTimeline>
                  {/* Every recorded status change, collapsed: the steps above already show where the application stands. */}
                  <AegovAccordion isBordered size="sm" className="mt-6 block">
                    <AegovAccordionItem heading={t('details.timeline')}>
                      <StatusTimeline history={app.history} />
                    </AegovAccordionItem>
                  </AegovAccordion>
                </Panel>

                <Panel title={t('details.data')} id="data" icon={FileTextIcon}>
                  {isEntityRegistrationData(app.data) ? <EntityRegistrationSummary data={app.data} /> : <ApplicationDataView form={app.form} data={app.data} />}
                </Panel>
                <Panel title={t('details.documents')} id="documents" icon={FileIcon}>
                  {data.documents.length === 0 ? (
                    <InlineEmpty icon={FileTextIcon}>{t('details.noDocuments')}</InlineEmpty>
                  ) : <DocumentsList documents={data.documents} onError={setActionError} />}
                </Panel>
              </div>

              <aside className="flex min-w-0 flex-col gap-6">
                <Panel title={t('track.details')} id="details" icon={InfoIcon}>
                  <DescriptionList
                    columns={1}
                    items={[
                      { term: t('applications.submitted'), value: formatDateTime(app.submittedAt) },
                      ...(app.onBehalfOf ? [{ term: t('registryX.appliedFor'), value: <AegovLink href={localePath(`/entities/${app.onBehalfOf.organizationId}`)}>{l(app.onBehalfOf.name)}</AegovLink> }] : []),
                      ...(app.submittedBy ? [{ term: t('registryX.submittedBy'), value: l(app.submittedBy) }] : []),
                      ...(app.subjectItem ? [{ term: t('registryX.aboutItem'), value: <AegovLink href={localePath(`/licences/${app.subjectItem.itemId}`)}><span dir="ltr">{app.subjectItem.number}</span></AegovLink> }] : []),
                    ]}
                  />
                  {canCancel && (
                    <div className="mt-5 border-t border-aeblack-100 pt-4">
                      <AegovButton appearance="link" variant="danger" size="sm" onAegovButtonClick={() => setConfirmCancel(true)}>
                        <ProhibitIcon className="size-4" />
                        {t('details.cancel')}
                      </AegovButton>
                    </div>
                  )}
                </Panel>

                <Panel title={t('details.payment')} id="payment" icon={CreditCardIcon}>
                  {data.payment?.status === 'Paid' ? (
                    <>
                      {paid && <p className="mb-3 font-semibold text-aeblack-800" role="status">{t('details.paymentSuccess')}</p>}
                      <PaymentReceipt app={app} payment={data.payment} />
                    </>
                  ) : app.paymentStatus === 'NotRequired' ? (
                    <p className="text-aeblack-600">{t('details.noPayment')}</p>
                  ) : (
                    <>
                      <DescriptionList
                        columns={1}
                        items={[
                          ...(amount ? [{ term: app.paymentStatus === 'Paid' ? t('details.amount') : t('details.amountDue'), value: <span className="text-lg tabular-nums">{money(amount, currency)}</span> }] : []),
                          { term: t('details.paymentStatus'), value: <PaymentStatusBadge status={data.payment?.status ?? app.paymentStatus} /> },
                          ...(data.payment?.paidAt ? [{ term: t('details.paidAt'), value: formatDateTime(data.payment.paidAt) }] : []),
                          ...(data.payment?.transactionReference ? [{ term: t('details.transaction'), value: <span dir="ltr" className="tabular-nums">{data.payment.transactionReference}</span> }] : []),
                        ]}
                      />
                      {app.paymentStatus === 'Pending' && !canManage && <p className="mt-4 text-aeblack-600">{t('registryX.notAuthorisedToAct')}</p>}
                    </>
                  )}
                </Panel>

                <Panel title={t('track.help')} id="help" icon={QuestionIcon}>
                  <p className="text-aeblack-600">
                    {t('track.helpText')}{' '}
                    <bdi dir="ltr" className="font-medium text-aeblack-800 tabular-nums">{app.referenceNumber}</bdi>
                  </p>
                  <div className="mt-4">
                    <AegovLink href="tel:8001222" appearance="outline" variant="primary">
                      <PhoneIcon className="size-5" />
                      <span dir="ltr">800 1222</span>
                    </AegovLink>
                  </div>
                </Panel>
              </aside>
            </div>

            {/* Phones: the one action the citizen owes stays in reach. */}
            {(mustPay || mustCorrect) && (
              <div
                inert={actionInView}
                aria-hidden={actionInView || undefined}
                className={cn('pb-safe fixed inset-x-0 bottom-0 z-30 border-t border-aeblack-100 bg-whitely-50 p-4 transition-transform duration-200 ease-out lg:hidden', actionInView && 'translate-y-full')}
              >
                {mustCorrect ? (
                  <AegovLink href={localePath(`/applications/${app.id}/correct`)} appearance="solid" variant="primary" className="flex w-full justify-center">
                    <EditIcon className="size-5" />
                    {t('details.correctAndResubmit')}
                  </AegovLink>
                ) : app.paymentId ? (
                  <AegovButton isFull size="lg" onAegovButtonClick={() => setReviewPayment(true)}>
                    <CreditCardIcon className="size-5" />
                    {t('payReview.reviewAndPay')}
                  </AegovButton>
                ) : null}
              </div>
            )}

            {amount ? (
              <PaymentReview
                app={app}
                amount={amount}
                currency={currency}
                payer={app.onBehalfOf ? l(app.onBehalfOf.name) : user ? displayName(user, lang) : ''}
                open={reviewPayment}
                busy={busy === 'pay'}
                onClose={() => setReviewPayment(false)}
                onConfirm={() => void pay()}
              />
            ) : null}
            <AegovModal isOpen={confirmCancel} label={t('details.cancelTitle')} size="sm" onAegovModalClose={() => setConfirmCancel(false)}>
              <div className="flex flex-col gap-5">
                <h2 className="text-lg font-bold text-aeblack-800">{t('details.cancelTitle')}</h2>
                <p className="text-aeblack-600">{t('details.cancelText', { ref: app.referenceNumber })}</p>
                <div className="flex flex-wrap justify-end gap-3">
                  <AegovButton appearance="outline" variant="primary" onAegovButtonClick={() => setConfirmCancel(false)}>
                    {t('details.keep')}
                  </AegovButton>
                  <AegovButton variant="danger" isLoading={busy === 'cancel'} onAegovButtonClick={() => void cancel()}>
                    {t('details.cancelConfirm')}
                  </AegovButton>
                </div>
              </div>
            </AegovModal>
          </>
        )}
      </PageContainer>
    </main>
  )
}

/** The officer's reasons (a short list, in the reader's language) and note, as given with a decision. */
function DecisionDetails({ reasons, note }: { reasons?: DecisionReason[]; note?: string | null }) {
  const { l } = useLocale()
  return (
    <>
      {!!reasons?.length && (
        <ul className="list-disc ps-5">
          {reasons.map((r) => (
            <li key={r.code}>{l(r.label)}</li>
          ))}
        </ul>
      )}
      {note && <p className={reasons?.length ? 'mt-2' : undefined}>{note}</p>}
    </>
  )
}
