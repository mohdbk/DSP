import { AegovLink } from '@aegov/designsystem-react'
import { StatusBadge, fetchList, listQuery, useAsync, useLocale, type ApplicationDraftSummary, type ApplicationSummary, type Certificate, localePath } from '@dsp/shared'
import { ArrowEndIcon, CertificateIcon, CoinsIcon, EditIcon, FileTextIcon, LinkRow, Loadable, PageContainer, Panel, TrayIcon } from '@dsp/ui'
import { useAuth } from 'react-oidc-context'
import { placeholderApplications } from '../lib/accountPlaceholders'
import { listApplications, listNeedsAction } from '../lib/applicationLists'


interface AccountSnapshot {
  actions: ApplicationSummary[]
  actionCount: number
  recent: ApplicationSummary[]
  drafts: ApplicationDraftSummary[]
  certificate?: Certificate
}

async function loadSnapshot(signal: AbortSignal): Promise<AccountSnapshot> {
  const [actions, recent, drafts, certificates] = await Promise.all([
    listNeedsAction(signal, 3),
    listApplications(listQuery({ sort: ['-updatedAt'], pageSize: 3 }), signal),
    fetchList<ApplicationDraftSummary>('/applications/drafts', listQuery({ sort: ['-updatedAt'], pageSize: 3 }), signal).catch(() => ({ items: [], page: 1, pageSize: 3, totalCount: 0 })),
    fetchList<Certificate>('/documents/certificates/mine', listQuery({ sort: ['-issuedAt'], pageSize: 1 }), signal).catch(() => ({ items: [], page: 1, pageSize: 1, totalCount: 0 })),
  ])
  return { actions: actions.items, actionCount: actions.totalCount, recent: recent.items, drafts: drafts.items, certificate: certificates.items[0] }
}

/**
 * Signed-in home: what needs the citizen now (pay or correct, with amounts), their latest applications, unfinished
 * drafts and newest certificate, above the public hero. Renders nothing for visitors or when there is nothing yet.
 */
export function AccountStrip() {
  const auth = useAuth()
  const snap = useAsync((signal) => (auth.isAuthenticated ? loadSnapshot(signal) : Promise.resolve(null)), `account-strip:${auth.user?.profile.sub ?? ''}`)
  const data = snap.data
  // While the first snapshot loads, its auto skeleton holds the strip's place, so the hero doesn't jump down later.
  if (auth.isAuthenticated && !data && snap.loading) {
    return (
      <Loadable loading>
        <Strip data={placeholderSnapshot} />
      </Loadable>
    )
  }
  if (!auth.isAuthenticated || !data || (!data.actions.length && !data.recent.length && !data.drafts.length && !data.certificate)) return null
  return <Strip data={data} />
}

/** A typical snapshot (one payment owed, two recent applications), painted as the loading skeleton. Never shown as text. */
const placeholderSnapshot: AccountSnapshot = {
  actions: placeholderApplications(1).map((a) => ({ ...a, actionRequired: { type: 'Pay' as const }, amountDue: 150 })),
  actionCount: 1,
  recent: placeholderApplications(2),
  drafts: [],
}

function Strip({ data }: { data: AccountSnapshot }) {
  const { t, l, money, formatDate } = useLocale()
  return (
    <PageContainer className="pt-4">
      <Panel
        id="account-strip"
        title={t('accountStrip.title')}
        action={
          <AegovLink href={localePath('/applications')}>
            {t('nav.myApplications')}
            <ArrowEndIcon className="size-4" />
          </AegovLink>
        }
      >
        <div className="grid grid-cols-1 gap-6 lg:grid-cols-3">
          {data.actions.length > 0 && (
            <section aria-labelledby="strip-actions" className="min-w-0 border-t border-aeblack-100 pt-5 first:border-t-0 first:pt-0 lg:border-t-0 lg:pt-0">
              <h3 id="strip-actions" className="mb-3 text-base font-bold text-aeblack-800">
                {t('accountStrip.needsAction', { count: data.actionCount })}
              </h3>
              <ul className="flex flex-col gap-1">
                {data.actions.map((a) => {
                  const pay = a.actionRequired?.type === 'Pay'
                  return (
                    <li key={a.id} className="min-w-0">
                      <LinkRow
                        href={localePath(pay ? `/applications/${a.id}#owed-action` : `/applications/${a.id}/correct`)}
                        icon={pay ? CoinsIcon : EditIcon}
                        value={
                          <>
                            <span className="block truncate">{l(a.serviceName)}</span>
                            <span className="block text-sm font-normal text-aeblack-600">
                              {pay ? (
                                <>
                                  {t('applications.pay')}
                                  {a.amountDue ? <> {money(a.amountDue, a.currency)}</> : null}
                                </>
                              ) : (
                                t('applications.correct')
                              )}
                            </span>
                          </>
                        }
                      />
                    </li>
                  )
                })}
              </ul>
            </section>
          )}
          {data.recent.length > 0 && (
            <section aria-labelledby="strip-recent" className="min-w-0 border-t border-aeblack-100 pt-5 first:border-t-0 first:pt-0 lg:border-t-0 lg:pt-0">
              <h3 id="strip-recent" className="mb-3 text-base font-bold text-aeblack-800">
                {t('accountStrip.recent')}
              </h3>
              <ul className="flex flex-col gap-1">
                {data.recent.map((a) => (
                  <li key={a.id} className="min-w-0">
                    <LinkRow
                      href={localePath(`/applications/${a.id}`)}
                      icon={TrayIcon}
                      value={
                        <span className="flex min-w-0 items-center justify-between gap-3 font-normal">
                          <span className="min-w-0 truncate">{l(a.serviceName)}</span>
                          <StatusBadge status={a.status} name={a.statusName} />
                        </span>
                      }
                    />
                  </li>
                ))}
              </ul>
            </section>
          )}
          {(data.drafts.length > 0 || data.certificate) && (
            <section aria-labelledby="strip-more" className="min-w-0 border-t border-aeblack-100 pt-5 first:border-t-0 first:pt-0 lg:border-t-0 lg:pt-0">
              <h3 id="strip-more" className="sr-only">
                {t('accountStrip.more')}
              </h3>
              {data.drafts.length > 0 && (
                <>
                  <p className="mb-2 font-semibold text-aeblack-800">{t('accountStrip.drafts')}</p>
                  <ul className="mb-4 flex flex-col gap-2">
                    {data.drafts.map((d) => (
                      <li key={d.serviceId} className="min-w-0">
                        <LinkRow
                            href={localePath(`/services/${d.serviceId}/apply`)}
                            icon={FileTextIcon}
                            value={
                              <span className="flex min-w-0 items-center justify-between gap-3 font-normal">
                                <span className="min-w-0 truncate">{l(d.serviceName)}</span>
                                <span className="shrink-0 text-sm text-aeblack-500">{formatDate(d.updatedAt)}</span>
                              </span>
                            }
                          />
                      </li>
                    ))}
                  </ul>
                </>
              )}
              {data.certificate && (
                <LinkRow href={localePath('/certificates')} icon={CertificateIcon} label={t('accountStrip.latestCertificate')} value={<span className="block truncate">{l(data.certificate.title)}</span>} />
              )}
            </section>
          )}
        </div>
      </Panel>
    </PageContainer>
  )
}
