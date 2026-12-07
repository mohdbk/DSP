import { AegovButton, AegovLink } from '@aegov/designsystem-react'
import { certificatesApi, fetchList, ProblemAlert, useLocale, useServerList, type Certificate, localePath } from '@dsp/shared'
import { DownloadIcon, EmptyState, Loadable, PageContainer, PageHeader, RefreshIcon, SealCheckIcon, Surface, cn, useEnterOnce } from '@dsp/ui'
import { useState } from 'react'
import { FacetFilter, ListPagination, ListSearch, ListSort, ListStatus } from '../components/ListControls'
import { LoadProblem } from '../components/LoadProblem'
import { CertificateStatusBadge } from '../lib/certificates'
import { useLiveList } from '../lib/useLiveList'

/** Certificates issued to the citizen or to the organisations they represent, with their status and PDF. */
export default function MyCertificates() {
  const { t, l, formatDate } = useLocale()
  const list = useServerList<Certificate>((q, signal) => fetchList<Certificate>('/documents/certificates/mine', q, signal), {
    defaults: { sort: ['-issuedAt'], pageSize: 20, facets: ['status'] },
  })
  const { data: page, error, loading, reload } = list
  const data = page?.items
  const updated = useLiveList(reload, loading)
  const filtered = !!list.query.q || Object.keys(list.query.filters).length > 0
  const statusLabel = (s: string) => t(`certificatesX.status.${s}`, { defaultValue: s })
  const statusOptions = (page?.facets?.status ?? []).map((f) => ({ value: f.value, label: statusLabel(f.value) }))
  const [downloading, setDownloading] = useState<string>()
  const [downloadError, setDownloadError] = useState<unknown>()
  const pendingFirst = loading && !data
  // Cards enter with the first results only; later searches, filters and pages show at once.
  const enterOnce = useEnterOnce(!pendingFirst)

  const download = async (c: Certificate) => {
    setDownloading(c.id)
    setDownloadError(undefined)
    try {
      await certificatesApi.download(c)
    } catch (err) {
      setDownloadError(err)
    } finally {
      setDownloading(undefined)
    }
  }

  return (
    <PageContainer as="main" id="main-content" className="pt-8 pb-16">
      <PageHeader
        title={t('certificatesX.title')}
        lead={t('certificatesX.leadEntities')}
      />
      {pendingFirst && (
        <p role="status" className="sr-only">
          {t('common.loading')}
        </p>
      )}
      <LoadProblem error={error} reload={reload} notFoundTitle={t('certificatesX.title')} backHref="/" backLabel={t('common.goHome')} />
      <ProblemAlert error={downloadError} />
      {page && page.totalCount === 0 && !filtered && (
        <EmptyState
          icon={<SealCheckIcon weight="duotone" className="size-9" />}
          title={t('certificatesX.empty')}
          actions={
            <AegovLink href={localePath('/services')} appearance="solid" variant="primary">
              {t('applications.browse')}
            </AegovLink>
          }
        >
          {t('certificatesX.emptyHint')}
        </EmptyState>
      )}
      {page && (page.totalCount > 0 || filtered) && (
        <>
          <div className="mb-6">
            <Surface className="flex flex-col gap-5">
            <div className="flex flex-wrap items-end gap-4">
              <ListSearch list={list} id="certificates-search" label={t('certificatesX.search')} />
              <ListSort
                list={list}
                id="certificates-sort"
                options={[
                  { value: '-issuedAt', label: t('lists.newestFirst') },
                  { value: 'issuedAt', label: t('lists.oldestFirst') },
                  { value: 'expiresAt', label: t('certificatesX.sortExpiring') },
                ]}
              />
            </div>
            {statusOptions.length > 1 && <FacetFilter list={list} field="status" label={t('certificatesX.statusLabel')} options={statusOptions} />}
            </Surface>
          </div>
          <div className="mb-4">
            <ListStatus
              list={list}
              labelFor={(field, value) => (field === 'status' ? statusLabel(value) : value)}
              extra={
                <p className="flex items-center gap-2 text-sm text-aeblack-500">
                  {updated}
                  <AegovButton appearance="link" variant="neutral-max" size="sm" isLoading={loading && !!page} onAegovButtonClick={reload}>
                    <RefreshIcon className="size-4" />
                    {t('common.refresh')}
                  </AegovButton>
                </p>
              }
            />
          </div>
          {page.totalCount === 0 && (
            <EmptyState icon={<SealCheckIcon weight="duotone" className="size-9" />} title={t('lists.noMatches')}>
              {t('lists.noMatchesHint')}
            </EmptyState>
          )}
        </>
      )}
      <Loadable loading={pendingFirst}>
        <ul className={cn('stagger-children transition-opacity duration-200 grid grid-cols-1 gap-3 md:grid-cols-2', enterOnce, loading && !pendingFirst && 'opacity-60')}>
          {(data ?? []).map((c) => (
            <li key={c.id} className="min-w-0">
              <Surface className="flex flex-col gap-3">
              <div className="flex items-start justify-between gap-3">
                <span className="font-semibold text-aeblack-800">{l(c.title)}</span>
                <CertificateStatusBadge status={c.status} />
              </div>
              <dl className="grid grid-cols-2 gap-x-4 gap-y-1 text-sm">
                <dt className="text-aeblack-500">{t('certificatesX.number')}</dt>
                <dd dir="ltr" className="text-end font-mono text-aeblack-800 rtl:text-start">
                  {c.number}
                </dd>
                <dt className="text-aeblack-500">{t('certificatesX.holder')}</dt>
                <dd className="text-end rtl:text-start">{l(c.holderName)}</dd>
                <dt className="text-aeblack-500">{t('certificatesX.issued')}</dt>
                <dd className="text-end rtl:text-start">{formatDate(c.issuedAt)}</dd>
                {c.expiresAt && (
                  <>
                    <dt className="text-aeblack-500">{t('certificatesX.validUntil')}</dt>
                    <dd className="text-end rtl:text-start">{formatDate(c.expiresAt)}</dd>
                  </>
                )}
              </dl>
              <div className="flex flex-wrap gap-2">
                <AegovButton size="sm" appearance="outline" isLoading={downloading === c.id} onAegovButtonClick={() => void download(c)}>
                  <DownloadIcon className="size-4" />
                  {t('certificatesX.download')}
                </AegovButton>
                <AegovLink href={localePath(`/verify/${c.verificationCode}`)} size="sm">
                  {t('certificatesX.verifyLink')}
                </AegovLink>
              </div>
              </Surface>
            </li>
          ))}
        </ul>
      </Loadable>
      <ListPagination list={list} />
    </PageContainer>
  )
}
