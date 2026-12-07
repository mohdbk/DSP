import { AegovBreadcrumbs, AegovBreadcrumbsItem, AegovButton, AegovCallout, AegovLink, AegovTimeline, AegovTimelineStep } from '@aegov/designsystem-react'
import { registryApi, useAsync, useLocale, usePageTitle, useToast, localePath } from '@dsp/shared'
import { BuildingsIcon, CalendarIcon, CheckIcon, ClockIcon, DescriptionList, Fact, FactGrid, FileTextIcon, InfoIcon, InlineEmpty, LinkIcon, ListChecksIcon, PageContainer, Panel, QueueIcon, SealCheckIcon, SkeletonDetail, UserIcon } from '@dsp/ui'
import { useParams } from 'react-router'
import { ItemStatusBadge } from '../lib/registry'
import { humanizeKey, useDataValue } from '../lib/registryFormat'
import { LoadProblem } from '../components/LoadProblem'

export default function LicenceDetail() {
  const { id = '' } = useParams()
  const { t, l, formatDate, formatDateTime } = useLocale()
  const formatValue = useDataValue()
  const { data: item, error, loading, reload } = useAsync((signal) => registryApi.item(id, signal), `registry:item:${id}`)
  usePageTitle(item ? `${l(item.typeName)} ${item.number}` : undefined)
  const dataEntries = Object.entries(item?.data ?? {})
  const history = [...(item?.history ?? [])].sort((a, b) => a.at.localeCompare(b.at))

  return (
    <PageContainer as="main" id="main-content" className="pt-4 pb-16">
      <AegovBreadcrumbs key={item?.id ?? '-'} separator="chevron">
        <AegovBreadcrumbsItem href={localePath('/')}>{t('nav.home')}</AegovBreadcrumbsItem>
        <AegovBreadcrumbsItem href={localePath('/licences')}>{t('registryX.recordsTitle')}</AegovBreadcrumbsItem>
        {item && <AegovBreadcrumbsItem>{item.number}</AegovBreadcrumbsItem>}
      </AegovBreadcrumbs>
      {loading && !item && <SkeletonDetail />}
      <LoadProblem error={error} reload={reload} notFoundTitle={t('registryX.notFoundTitle')} backHref={'/licences'} backLabel={t('account.records')} />

      {item && (
        <>
          <header className="enter mt-6 mb-6 min-w-0 max-w-3xl">
            <p className="flex flex-wrap items-center gap-x-3 gap-y-2 text-aeblack-600">
              <ItemStatusBadge status={item.status} />
              <bdi dir="ltr" className="font-medium text-aeblack-800 tabular-nums">{item.number}</bdi>
            </p>
            <h1 className="mt-3 text-h4 leading-tight font-bold tracking-tight text-balance text-aeblack-800 sm:text-h3">{l(item.typeName)}</h1>
          </header>

          <FactGrid>
            <Fact label={t('registryX.validUntil')} icon={CalendarIcon}>{item.expiresAt ? formatDate(item.expiresAt) : t('registryX.noExpiry')}</Fact>
            <Fact label={t('registryX.issuedOn')} icon={CalendarIcon}>{formatDate(item.issuedAt)}</Fact>
            <Fact label={t('registryX.heldBy')} icon={item.holder.kind === 'Entity' ? BuildingsIcon : UserIcon} valueKey={item.holder.id}>
              {item.holder.kind === 'Entity' ? (
                <AegovLink href={localePath(`/entities/${item.holder.id}`)}>{l(item.holder.name)}</AegovLink>
              ) : (
                t('registryX.heldByMe')
              )}
            </Fact>
          </FactGrid>

          {item.status !== 'Active' && (
            <AegovCallout variant={item.status === 'Suspended' || item.status === 'Expired' ? 'warning' : 'error'} className="mt-6 block">
              {t(`registryX.itemStatusNote.${item.status}`)}
            </AegovCallout>
          )}

          <div className="stagger-children mt-6 grid grid-cols-1 gap-6 lg:grid-cols-3">
            <div className="flex min-w-0 flex-col gap-6 lg:col-span-2">
              <Panel title={t('registryX.details')} id="details" icon={ListChecksIcon}>
                {dataEntries.length === 0 ? (
                  <InlineEmpty icon={FileTextIcon}>{t('registryX.noDetails')}</InlineEmpty>
                ) : (
                  <DescriptionList items={dataEntries.map(([k, v]) => ({ key: k, term: humanizeKey(k), value: formatValue(v) }))} />
                )}
              </Panel>

              {(item.parentItemId || item.children.length > 0) && (
                <Panel title={t('registryX.related')} id="related" icon={LinkIcon}>
                  {item.parentItemId && (
                    <p className="mb-4">
                      <AegovLink href={localePath(`/licences/${item.parentItemId}`)}>{t('registryX.viewParent')}</AegovLink>
                    </p>
                  )}
                  {item.children.length > 0 && (
                    <>
                      <h3 className="mb-3 text-base font-bold text-aeblack-800">{t('registryX.children', { count: item.children.length })}</h3>
                      <ul className="flex flex-col divide-y divide-aeblack-100">
                        {item.children.map((c) => (
                          <li key={c.id} className="flex flex-wrap items-center justify-between gap-3 py-3">
                            <span>
                              <AegovLink href={localePath(`/licences/${c.id}`)}>
                                <span dir="ltr">{c.number}</span>
                              </AegovLink>
                              <span className="ms-2 text-sm text-aeblack-500">{l(c.typeName)}</span>
                            </span>
                            <ItemStatusBadge status={c.status} />
                          </li>
                        ))}
                      </ul>
                    </>
                  )}
                </Panel>
              )}
            </div>

            <aside className="flex min-w-0 flex-col gap-6">
              <Panel title={t('registryX.validity')} id="validity" icon={InfoIcon}>
                <DescriptionList
                  columns={1}
                  items={[
                    { term: t('registryX.issuedOn'), value: formatDate(item.issuedAt) },
                    { term: t('registryX.validUntil'), value: item.expiresAt ? formatDate(item.expiresAt) : t('registryX.noExpiry') },
                    ...(item.holder.entityVersion ? [{ term: t('registryX.profileVersion'), value: item.holder.entityVersion }] : []),
                    ...(item.sourceApplicationId
                      ? [{ term: t('registryX.fromApplication'), value: <AegovLink href={localePath(`/applications/${item.sourceApplicationId}`)}>{t('registryX.viewApplication')}</AegovLink> }]
                      : []),
                  ]}
                />
              </Panel>

              {item.verificationCode && <VerificationPanel code={item.verificationCode} />}

              <Panel title={t('registryX.history')} id="history" icon={QueueIcon}>
                <AegovTimeline key={`${history.length}-${history.at(-1)?.at ?? ''}`} orientation="vertical" variant="compact">
                  {history.map((h, i) => {
                    const last = i === history.length - 1
                    const description = [formatDateTime(h.at), h.note].filter(Boolean).join(' · ')
                    return (
                      <AegovTimelineStep key={`${h.action}-${h.at}-${i}`} status={last ? 'active' : 'completed'} description={description}>
                        <span slot="icon">{last ? <ClockIcon className="size-4" /> : <CheckIcon className="size-4" />}</span>
                        {t(`registryX.action.${h.action}`, { defaultValue: h.action })}
                      </AegovTimelineStep>
                    )
                  })}
                </AegovTimeline>
              </Panel>
            </aside>
          </div>
        </>
      )}
    </PageContainer>
  )
}

/** The code the holder shares so a bank, landlord or other party can check the record on the public verify page. */
function VerificationPanel({ code }: { code: string }) {
  const { t } = useLocale()
  const toast = useToast()
  const link = `${window.location.origin}/verify/${code}`
  return (
    <Panel title={t('verifyX.yourCode')} id="verification" icon={SealCheckIcon}>
      {/* Lines up with the heading in either direction; the code itself always reads left to right. */}
      <p className="font-mono text-xl font-bold tracking-wider text-aeblack-800">
        <bdi dir="ltr">{code}</bdi>
      </p>
      <p className="mt-2 text-sm text-aeblack-600">{t('verifyX.yourCodeHelp')}</p>
      <div className="mt-4 flex flex-wrap items-center gap-x-4 gap-y-2">
        <AegovButton
          appearance="outline"
          variant="primary"
          size="sm"
          onAegovButtonClick={() =>
            void navigator.clipboard.writeText(link).then(
              () => toast.success(t('verifyX.linkCopied')),
              () => toast.error(t('verifyX.copyFailed')),
            )
          }
        >
          <LinkIcon className="size-4" />
          {t('verifyX.copyLink')}
        </AegovButton>
        <AegovLink href={localePath(`/verify/${code}`)}>{t('verifyX.openVerify')}</AegovLink>
      </div>
    </Panel>
  )
}
