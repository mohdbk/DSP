import { AegovBreadcrumbs, AegovBreadcrumbsItem, AegovButton, AegovCallout, AegovLink } from '@aegov/designsystem-react'
import { ProblemAlert, applicationsApi, catalogApi, useAsync, useLocale, type CreateApplicationResponse, type ServiceDocumentItem, localePath } from '@dsp/shared'
import { SuccessIcon, PageContainer, PageHeader, SkeletonDetail } from '@dsp/ui'
import { useState } from 'react'
import { useNavigate, useParams } from 'react-router'
import { EntityRegistrationForm } from '../components/EntityRegistrationForm'
import { allDocuments } from '../lib/documents'
import { toRegistrationData } from '../lib/entityRegistration'
import { uploadDocuments } from '../lib/uploadDocuments'
import { allEntityTypes } from '../lib/accountLists'

/**
 * Registers an entity through its type's hidden registration service (started from the profile, never the catalogue):
 * the request is submitted as an application, reviewed by an officer, and the entity is created on approval.
 */
export default function RegisterEntityPage() {
  const { typeCode = '' } = useParams()
  const { t, l, formatList } = useLocale()
  const navigate = useNavigate()
  const types = useAsync((signal) => allEntityTypes(signal), 'registry:entity-types')
  const type = types.data?.find((x) => x.code === typeCode)
  // The catalogue resolves a service by id, slug or code, so the registration service code is used as is.
  const serviceKey = type?.registrationServiceCode ?? undefined
  const service = useAsync((signal) => (serviceKey ? catalogApi.service(serviceKey, signal) : Promise.resolve(undefined)), `catalog:service:${serviceKey ?? '-'}`)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<unknown>()
  const [done, setDone] = useState<{ app: CreateApplicationResponse; failed: ServiceDocumentItem[] }>()

  const doc = service.data?.document
  const loading = types.loading || (!!serviceKey && service.loading && !service.data)

  return (
    <PageContainer as="main" id="main-content" className="pt-4 pb-16">
      <AegovBreadcrumbs separator="chevron">
        <AegovBreadcrumbsItem href={localePath('/entities')}>{t('entitiesX.title')}</AegovBreadcrumbsItem>
        <AegovBreadcrumbsItem>{t('entityRegX.breadcrumb')}</AegovBreadcrumbsItem>
      </AegovBreadcrumbs>
      {loading && <SkeletonDetail facts={0} aside={false} />}
      <ProblemAlert error={types.error ?? service.error} />
      {types.data && !type && (
        <AegovCallout variant="warning" className="mt-6 block">
          {t('entityRegX.unknownType')}
        </AegovCallout>
      )}
      {type && !type.registrationServiceCode && (
        <AegovCallout variant="info" className="mt-6 block">
          <p>{t('entityRegX.directRegistration')}</p>
          <div slot="actions">
            <AegovLink href={localePath('/entities')}>{t('entitiesX.title')}</AegovLink>
          </div>
        </AegovCallout>
      )}

      {done && (
        <div className="mt-6 max-w-3xl">
          <AegovCallout variant={done.failed.length ? 'warning' : 'success'} className="block">
            <p className="flex items-center gap-2 font-semibold">
              <SuccessIcon className="size-6" />
              {t('entityRegX.submittedTitle', { ref: done.app.referenceNumber })}
            </p>
            <p>{t('entityRegX.submittedText')}</p>
            {done.failed.length > 0 && <p>{t('apply.uploadFailedText', { ref: done.app.referenceNumber, docs: formatList(done.failed.map((d) => l(d.name))) })}</p>}
            <div slot="actions" className="flex flex-wrap gap-3">
              <AegovButton onAegovButtonClick={() => navigate(`/applications/${done.app.id}`)}>{t('apply.goToApplication')}</AegovButton>
              <AegovLink href={localePath('/entities')}>{t('entitiesX.title')}</AegovLink>
            </div>
          </AegovCallout>
        </div>
      )}

      {type && doc && service.data && !done && (
        <div className="mt-6 max-w-3xl">
          <PageHeader title={t('entitiesX.registerTypeTitle', { type: l(type.name) })} lead={t('entityRegX.intro')} />
          <EntityRegistrationForm
            type={type}
            documentGroups={doc.documentGroups ?? []}
            termsText={doc.termsAndConditions ? l(doc.termsAndConditions) : undefined}
            busy={busy}
            error={error}
            submitLabel={busy ? t('apply.submitting') : t('entityRegX.submit')}
            actions={
              <AegovLink href={localePath('/entities')} appearance="outline" variant="neutral-max" size="lg">
                {t('common.cancel')}
              </AegovLink>
            }
            onSubmit={async (data, files) => {
              setBusy(true)
              setError(undefined)
              try {
                const app = await applicationsApi.create(service.data!.id, toRegistrationData(type, data) as unknown as Record<string, unknown>)
                const { failed, lastError } = await uploadDocuments(app.id, allDocuments(doc.documentGroups), files)
                if (lastError) setError(lastError)
                setDone({ app, failed })
                window.scrollTo({ top: 0, behavior: 'smooth' })
              } catch (err) {
                setError(err)
                window.scrollTo({ top: 0, behavior: 'smooth' })
              } finally {
                setBusy(false)
              }
            }}
          />
        </div>
      )}
    </PageContainer>
  )
}
