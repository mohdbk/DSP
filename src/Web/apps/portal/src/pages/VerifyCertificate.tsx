import { AegovButton, AegovCallout, AegovFormField, AegovInput, AegovLabel } from '@aegov/designsystem-react'
import { ApiError, certificatesApi, ProblemAlert, registryApi, useAsync, useLocale, type CertificateStatus, type CertificateVerification, type RecordVerification, type RegistryItemStatus } from '@dsp/shared'
import { AutoSkeleton, PageContainer, PageHeader, PrintIcon, SealCheckIcon, Surface } from '@dsp/ui'
import { useState } from 'react'
import { useNavigate, useParams } from 'react-router'
import { CertificateStatusBadge } from '../lib/certificates'
import { printPart } from '../lib/print'
import { ItemStatusBadge } from '../lib/registry'

const CODE = /^[A-Z2-9]{12}$/

const calloutVariant = (status: CertificateStatus) => (status === 'Valid' ? 'success' : status === 'Revoked' ? 'error' : 'warning')
const recordVariant = (status: RegistryItemStatus) => (status === 'Active' ? 'success' : status === 'Revoked' || status === 'Cancelled' ? 'error' : 'warning')

type Verified = { kind: 'certificate'; result: CertificateVerification } | { kind: 'record'; result: RecordVerification }

const isNotFound = (err: unknown) => err instanceof ApiError && err.status === 404

/** One code box for both: a certificate's code (printed and QR-encoded on it), else a record's (shared by its holder). */
async function verify(code: string, signal: AbortSignal): Promise<Verified> {
  try {
    return { kind: 'certificate', result: await certificatesApi.verify(code, signal) }
  } catch (err) {
    if (!isNotFound(err)) throw err
    return { kind: 'record', result: await registryApi.verify(code, signal) }
  }
}

/** Public: confirms a certificate or a record (licence, branch…) from its verification code. No sign-in needed. */
export default function VerifyCertificate() {
  const { t, l, formatDate, formatDateTime } = useLocale()
  const [checkedAt] = useState(() => new Date().toISOString())
  const { code = '' } = useParams()
  const navigate = useNavigate()
  const normalized = code.trim().toUpperCase()
  const [input, setInput] = useState(normalized)
  const [inputError, setInputError] = useState<string>()
  const { data, error, loading } = useAsync(
    (signal) => (CODE.test(normalized) ? verify(normalized, signal) : Promise.resolve(null)),
    `verify:${normalized}`,
  )
  const notFound = isNotFound(error)

  const submit = () => {
    const value = input.replace(/[\s-]/g, '').toUpperCase()
    if (!CODE.test(value)) {
      setInputError(t('certificatesX.codeInvalid'))
      return
    }
    setInputError(undefined)
    navigate(`/verify/${value}`)
  }

  return (
    <PageContainer as="main" id="main-content" className="pt-8 pb-16">
      <PageHeader title={t('verifyX.title')} lead={t('verifyX.lead')} />
      {/* Label, then the input and its button in one row (same height, top-aligned), then the hint under both. */}
      <form
        className="mb-8 max-w-xl"
        onSubmit={(e) => {
          e.preventDefault()
          submit()
        }}
      >
        <AegovFormField fieldId="verify-code" isInvalid={!!inputError} errorMessage={inputError} hint={t('certificatesX.codeHint')}>
          <AegovLabel htmlFor="verify-code">{t('certificatesX.code')}</AegovLabel>
          <div className="flex items-start gap-3">
            <AegovInput fieldId="verify-code" size="lg" value={input} isRequired isInvalid={!!inputError} dir="ltr" className="min-w-0 flex-1" onAegovInputChange={(e) => setInput(e.detail.value)} />
            <AegovButton type="submit" size="lg" className="shrink-0">
              {t('certificatesX.verify')}
            </AegovButton>
          </div>
        </AegovFormField>
      </form>

      {loading && (
        // The result's place, painted as a skeleton (after 300 ms, so a quick answer never flashes it).
        <div role="status" aria-label={t('common.loading')} className="max-w-2xl">
          <AutoSkeleton>
            <Surface>
              <p className="font-semibold">placeholder placeholder placeholder</p>
              <p className="mt-2">placeholder placeholder placeholder placeholder placeholder placeholder</p>
              <p className="mt-1">placeholder placeholder placeholder placeholder</p>
            </Surface>
          </AutoSkeleton>
        </div>
      )}
      {normalized && !CODE.test(normalized) && (
        <AegovCallout variant="warning" className="block max-w-2xl" role="alert">
          <p className="font-semibold">{t('certificatesX.checkCodeTitle')}</p>
          <p>
            {normalized.replace(/[\s-]/g, '').length !== 12
              ? t('certificatesX.checkCodeLength', { count: normalized.replace(/[\s-]/g, '').length })
              : t('certificatesX.checkCodeCharacters')}
          </p>
        </AegovCallout>
      )}
      {notFound && (
        <AegovCallout variant="error" className="block" role="alert">
          <p className="font-semibold">{t('verifyX.notFoundTitle')}</p>
          <p>{t('verifyX.notFoundText')}</p>
        </AegovCallout>
      )}
      {!notFound && <ProblemAlert error={error} />}
      {data?.kind === 'record' && <RecordResult record={data.result} checkedAt={checkedAt} />}
      {data?.kind === 'certificate' && (
        <AegovCallout variant={calloutVariant(data.result.status)} className="block max-w-2xl" role="status" data-printable>
          <p className="flex flex-wrap items-center gap-3 text-lg font-semibold">
            {data.result.status === 'Valid' && <SealCheckIcon weight="fill" className="size-8 shrink-0" />}
            {t(`certificatesX.verdict.${data.result.status}`)}
          </p>
          <dl className="mt-3 grid grid-cols-1 gap-x-6 gap-y-1 text-sm sm:grid-cols-2">
            <dt className="text-aeblack-600">{t('certificatesX.certificate')}</dt>
            <dd>{l(data.result.title)}</dd>
            <dt className="text-aeblack-600">{t('certificatesX.number')}</dt>
            <dd dir="ltr" className="font-mono">
              {data.result.number}
            </dd>
            <dt className="text-aeblack-600">{t('certificatesX.holder')}</dt>
            <dd>{l(data.result.holderName)}</dd>
            <dt className="text-aeblack-600">{t('certificatesX.issued')}</dt>
            <dd>{formatDate(data.result.issuedAt)}</dd>
            {data.result.expiresAt && (
              <>
                <dt className="text-aeblack-600">{t('certificatesX.validUntil')}</dt>
                <dd>{formatDate(data.result.expiresAt)}</dd>
              </>
            )}
            <dt className="text-aeblack-600">{t('certificatesX.statusLabel')}</dt>
            <dd>
              <CertificateStatusBadge status={data.result.status} />
            </dd>
            {data.result.statusChangedAt && data.result.status !== 'Valid' && (
              <>
                <dt className="text-aeblack-600">{t('certificatesX.since')}</dt>
                <dd>{formatDate(data.result.statusChangedAt)}</dd>
              </>
            )}
          </dl>
          <div className="mt-4 flex flex-wrap items-center justify-between gap-3 border-t border-current/15 pt-3 text-sm">
            <p>{t('certificatesX.checkedAt', { time: formatDateTime(checkedAt) })}</p>
            <AegovButton appearance="outline" variant="neutral-max" size="sm" className="print:hidden" onAegovButtonClick={(e) => printPart(e.target)}>
              <PrintIcon className="size-4" />
              {t('certificatesX.printResult')}
            </AegovButton>
          </div>
        </AegovCallout>
      )}
    </PageContainer>
  )
}

function RecordResult({ record, checkedAt }: { record: RecordVerification; checkedAt: string }) {
  const { t, l, formatDate, formatDateTime } = useLocale()
  return (
    <AegovCallout variant={recordVariant(record.status)} className="block max-w-2xl" role="status" data-printable>
      <p className="flex flex-wrap items-center gap-3 text-lg font-semibold">
        {record.status === 'Active' && <SealCheckIcon weight="fill" className="size-8 shrink-0" />}
        {t(`verifyX.recordVerdict.${record.status}`, { type: l(record.typeName) })}
      </p>
      <dl className="mt-3 grid grid-cols-1 gap-x-6 gap-y-1 text-sm sm:grid-cols-2">
        <dt className="text-aeblack-600">{t('verifyX.recordType')}</dt>
        <dd>{l(record.typeName)}</dd>
        <dt className="text-aeblack-600">{t('verifyX.recordNumber')}</dt>
        <dd dir="ltr" className="font-mono">
          {record.number}
        </dd>
        {record.parentNumber && (
          <>
            <dt className="text-aeblack-600">{t('verifyX.partOf')}</dt>
            <dd dir="ltr" className="font-mono">
              {record.parentNumber}
            </dd>
          </>
        )}
        <dt className="text-aeblack-600">{t('verifyX.heldBy')}</dt>
        <dd>{l(record.holderName)}</dd>
        <dt className="text-aeblack-600">{t('certificatesX.issued')}</dt>
        <dd>{formatDate(record.issuedAt)}</dd>
        {record.expiresAt && (
          <>
            <dt className="text-aeblack-600">{t('certificatesX.validUntil')}</dt>
            <dd>{formatDate(record.expiresAt)}</dd>
          </>
        )}
        <dt className="text-aeblack-600">{t('certificatesX.statusLabel')}</dt>
        <dd>
          <ItemStatusBadge status={record.status} />
        </dd>
        {record.statusSince && (
          <>
            <dt className="text-aeblack-600">{t('certificatesX.since')}</dt>
            <dd>{formatDate(record.statusSince)}</dd>
          </>
        )}
      </dl>
      <div className="mt-4 flex flex-wrap items-center justify-between gap-3 border-t border-current/15 pt-3 text-sm">
        <p>{t('certificatesX.checkedAt', { time: formatDateTime(checkedAt) })}</p>
        <AegovButton appearance="outline" variant="neutral-max" size="sm" className="print:hidden" onAegovButtonClick={(e) => printPart(e.target)}>
          <PrintIcon className="size-4" />
          {t('certificatesX.printResult')}
        </AegovButton>
      </div>
    </AegovCallout>
  )
}
