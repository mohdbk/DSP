import { ApiError, catalogAdminApi, useAsync, useLocale, type AdminService, type ServiceDocument } from '@/shared'
import { CheckCircleIcon, FloppyDiskIcon, GlobeHemisphereEastIcon, MinusCircleIcon, PencilSimpleLineIcon, PowerIcon, RocketLaunchIcon, TrashIcon } from '@phosphor-icons/react'
import { useMemo, useState } from 'react'
import { useNavigate, useParams } from 'react-router'
import { toast } from 'sonner'
import { P } from '@/access/permissions'
import { useAccess } from '@/access/useAccess'
import { ConfirmDialog } from '@/components/app/ConfirmDialog'
import { DetailSkeleton, Page, PageHeader } from '@/components/app/Page'
import { DirtyIndicator, UnsavedChangesGuard } from '@/components/app/UnsavedChanges'
import { Badge } from '@/components/ui/badge'
import { problemText } from '@/components/app/problem'
import { ProblemAlert } from '@/components/app/ProblemAlert'
import { Spinner } from '@/components/app/Spinner'
import { useEmptyL } from '@/components/useEmptyL'
import { ToneBadge } from '@/components/app/StatusBadges'
import { Button } from '@/components/ui/button'
import { Tabs, TabsContent, TabsList, TabsTrigger } from '@/components/ui/tabs'
import { useCrumbLabel } from '@/layout/crumbs-context'
import { DocumentsTab, FaqsTab, FeesTab, StepsTab } from './ContentTabs'
import { FormTab } from './FormTab'
import { GeneralTab } from './GeneralTab'
import { RulesTab } from './RulesTab'
import { newServiceDocument } from './utils'
import { VersionsTab } from './VersionsTab'

type Busy = 'save' | 'publish' | 'discard' | 'toggle'
const TABS = ['general', 'fees', 'documents', 'steps', 'faqs', 'form', 'rules', 'versions'] as const
type Tab = (typeof TABS)[number]

/** Server field errors keyed by document path ("documentGroups[0].documents[1].name"), whatever the server's casing. */
export type FieldErrors = Record<string, string>

function fieldErrorsOf(err: unknown): FieldErrors {
  if (!(err instanceof ApiError) || !err.problem.errors) return {}
  const out: FieldErrors = {}
  for (const [key, messages] of Object.entries(err.problem.errors)) {
    const path = key
      .replace(/^document\./i, '')
      .split('.')
      .map((seg) => seg.charAt(0).toLowerCase() + seg.slice(1))
      .join('.')
    if (messages[0]) out[path] = messages[0]
  }
  return out
}

/** Which tab shows a field (for the error count on the tab). */
function tabOf(path: string): Tab {
  if (path.startsWith('fees')) return 'fees'
  if (path.startsWith('documentGroups')) return 'documents'
  if (path.startsWith('steps')) return 'steps'
  if (path.startsWith('faqs')) return 'faqs'
  if (path.startsWith('application.form') || path.startsWith('application/form')) return 'form'
  if (path.startsWith('application/rules')) return 'rules'
  return 'general'
}

function Editor({ service, onSaved }: { service?: AdminService; onSaved: (s: AdminService) => void }) {
  const { t, l } = useLocale()
  const { has } = useAccess()
  const navigate = useNavigate()
  const emptyL = useEmptyL()
  const topics = useAsync((signal) => catalogAdminApi.topics(signal), 'admin-topics')
  const [doc, setDoc] = useState<ServiceDocument>(() => structuredClone(service?.draft?.document ?? service?.published?.document ?? newServiceDocument(emptyL)))
  // What was last loaded or saved: anything else is unsaved (the guard asks before leaving).
  const [baseline, setBaseline] = useState(() => JSON.stringify(doc))
  const dirty = JSON.stringify(doc) !== baseline
  const [busy, setBusy] = useState<Busy>()
  const [error, setError] = useState<unknown>()
  const [confirm, setConfirm] = useState<'publish' | 'discard' | 'deactivate'>()
  const [tab, setTab] = useState<Tab>('general')
  const [submitted, setSubmitted] = useState(false)
  const canEdit = has(P.catalogEdit)
  const canPublish = has(P.catalogPublish)
  const fieldErrors = useMemo(() => fieldErrorsOf(error), [error])
  const errorCount = (id: Tab) => Object.keys(fieldErrors).filter((p) => tabOf(p) === id).length

  const run = async (kind: Busy, action: () => Promise<AdminService | void>, message: string) => {
    setBusy(kind)
    setError(undefined)
    try {
      const result = await action()
      toast.success(message)
      if (result) onSaved(result)
      if (kind === 'save' || kind === 'publish') setBaseline(JSON.stringify(doc))
      return result
    } catch (err) {
      setError(err)
      toast.error(problemText(err, t('common.errorTitle')))
      // Go to the first tab with a problem, so the errors next to the fields are visible.
      const first = Object.keys(fieldErrorsOf(err))[0]
      if (first) setTab(tabOf(first))
    } finally {
      setConfirm(undefined)
      setBusy(undefined)
    }
  }

  const save = async () => {
    setSubmitted(true)
    const result = await run('save', () => (service ? catalogAdminApi.saveDraft(service.id, doc) : catalogAdminApi.create(doc)), t('editor.saved'))
    // After the guard sees the saved state (next tick), move to the new service's address.
    if (result && !service) setTimeout(() => navigate(`/catalog/${result.id}`, { replace: true }), 0)
  }

  const discard = async () => {
    if (!service) return
    await run(
      'discard',
      async () => {
        await catalogAdminApi.discardDraft(service.id)
        const fresh = await catalogAdminApi.get(service.id)
        const next = structuredClone(fresh.published?.document ?? newServiceDocument(emptyL))
        setDoc(next)
        setBaseline(JSON.stringify(next))
        return fresh
      },
      t('editor.discarded'),
    )
  }

  const toggleActive = async () => {
    if (!service) return
    const active = service.isActive
    await run(
      'toggle',
      async () => {
        await (active ? catalogAdminApi.deactivate(service.id) : catalogAdminApi.activate(service.id))
        return catalogAdminApi.get(service.id)
      },
      t(active ? 'toast.deactivated' : 'toast.activated', { name: l(doc.name) || service.code }),
    )
  }

  const status = service?.draft ? t('editor.editingDraft', { v: service.draft.version }) : service?.published ? t('editor.editingPublished', { v: service.published.version }) : t('editor.editingNew')

  return (
    <>
      <PageHeader
        title={service ? t('editor.titleEdit', { name: l(doc.name) || service.code }) : t('editor.titleNew')}
        description={status}
        meta={
          service && (
            <div className="flex flex-wrap gap-1 pt-1">
              <ToneBadge tone={service.isActive ? 'green' : 'slate'} icon={service.isActive ? CheckCircleIcon : MinusCircleIcon} label={service.isActive ? t('catalog.active') : t('catalog.inactive')} />
              {service.published && <ToneBadge tone="techblue" icon={GlobeHemisphereEastIcon} label={t('catalog.published', { v: service.published.version })} />}
              {service.draft && <ToneBadge tone="gold" icon={PencilSimpleLineIcon} label={t('catalog.draft', { v: service.draft.version })} />}
            </div>
          )
        }
        actions={
          <>
            {canPublish && service?.published && (
              <Button variant="ghost" disabled={!!busy} onClick={() => (service.isActive ? setConfirm('deactivate') : void toggleActive())}>
                {busy === 'toggle' ? <Spinner /> : <PowerIcon aria-hidden="true" />}
                {service.isActive ? t('catalog.deactivate') : t('catalog.activate')}
              </Button>
            )}
            {canEdit && service?.draft && (
              <Button variant="outline" className="text-destructive hover:text-destructive" disabled={!!busy} onClick={() => setConfirm('discard')}>
                <TrashIcon aria-hidden="true" />
                {t('editor.discard')}
              </Button>
            )}
            {canPublish && service?.draft && (
              <Button variant="outline" disabled={!!busy} onClick={() => setConfirm('publish')}>
                <RocketLaunchIcon className="rtl:-scale-x-100" aria-hidden="true" />
                {t('editor.publish')}
              </Button>
            )}
            <DirtyIndicator dirty={dirty} />
            {canEdit && (
              <Button disabled={!!busy} onClick={() => void save()}>
                {busy === 'save' ? <Spinner /> : <FloppyDiskIcon aria-hidden="true" />}
                {t('editor.saveDraft')}
              </Button>
            )}
          </>
        }
      />
      <UnsavedChangesGuard dirty={dirty && !busy} />
      <ProblemAlert error={error ?? topics.error} hideFieldErrors={Object.keys(fieldErrors).length > 0} />

      <Tabs value={tab} onValueChange={(v) => setTab(v as Tab)}>
        <div className="-mx-1 -mt-1 overflow-x-auto overflow-y-hidden px-1 pt-1 pb-2">
          <TabsList>
            {TABS.map((id) => (
              <TabsTrigger key={id} value={id}>
                {id === 'steps' ? t('editor2.howToApply') : t(`editor.${id}`)}
                {errorCount(id) > 0 && (
                  <Badge variant="red" className="ms-0.5 h-5 min-w-5 rounded-full px-1.5 tabular-nums" aria-label={t('editor2.tabErrors', { count: errorCount(id) })}>
                    {errorCount(id)}
                  </Badge>
                )}
              </TabsTrigger>
            ))}
          </TabsList>
        </div>
        <TabsContent value="general" className="mt-2">
          <GeneralTab doc={doc} onChange={setDoc} topics={topics.data ?? []} codeLocked={!!service?.published} showErrors={submitted} errors={fieldErrors} />
        </TabsContent>
        <TabsContent value="fees" className="mt-2">
          <FeesTab doc={doc} onChange={setDoc} errors={fieldErrors} />
        </TabsContent>
        <TabsContent value="documents" className="mt-2">
          <DocumentsTab doc={doc} onChange={setDoc} errors={fieldErrors} />
        </TabsContent>
        <TabsContent value="steps" className="mt-2">
          <StepsTab doc={doc} onChange={setDoc} />
        </TabsContent>
        <TabsContent value="faqs" className="mt-2">
          <FaqsTab doc={doc} onChange={setDoc} />
        </TabsContent>
        <TabsContent value="form" className="mt-2">
          <FormTab doc={doc} onChange={setDoc} />
        </TabsContent>
        <TabsContent value="rules" className="mt-2">
          <RulesTab doc={doc} onChange={setDoc} errors={fieldErrors} />
        </TabsContent>
        <TabsContent value="versions" className="mt-2">
          <VersionsTab service={service} />
        </TabsContent>
      </Tabs>

      <ConfirmDialog
        open={confirm === 'publish'}
        onOpenChange={(o) => !o && setConfirm(undefined)}
        title={t('editor.publish')}
        description={t('editor.publishConfirm', { v: service?.draft?.version ?? '' })}
        confirmLabel={t('editor.publish')}
        busy={busy === 'publish'}
        onConfirm={() => service && void run('publish', () => catalogAdminApi.publishDraft(service.id), t('editor.publishedOk'))}
      />
      <ConfirmDialog
        open={confirm === 'discard'}
        onOpenChange={(o) => !o && setConfirm(undefined)}
        title={t('editor.discard')}
        description={t('editor.discardConfirm')}
        confirmLabel={t('editor.discard')}
        destructive
        busy={busy === 'discard'}
        onConfirm={() => void discard()}
      />
      <ConfirmDialog
        open={confirm === 'deactivate'}
        onOpenChange={(o) => !o && setConfirm(undefined)}
        title={t('catalog.deactivate')}
        description={t('catalog.deactivateConfirm', { name: l(doc.name) || service?.code || '' })}
        confirmLabel={t('catalog.deactivate')}
        destructive
        busy={busy === 'toggle'}
        onConfirm={() => void toggleActive()}
      />
    </>
  )
}

export default function ServiceEditor() {
  const { id } = useParams()
  const { t, l } = useLocale()
  const isNew = !id || id === 'new'
  const { data, error, loading, reload } = useAsync((signal) => (isNew ? Promise.resolve(undefined) : catalogAdminApi.get(id!, signal)), id ?? 'new')
  const [saved, setSaved] = useState<AdminService>()
  const service = saved?.id === id ? saved : data
  const current = service?.draft?.document ?? service?.published?.document
  useCrumbLabel(isNew ? undefined : (current && l(current.name)) || service?.code)

  return (
    <Page>
      {loading && !data && !isNew && <DetailSkeleton />}
      <ProblemAlert error={error} actions={<Button size="sm" variant="outline" onClick={reload}>{t('common.retry')}</Button>} />
      {(isNew || service) && <Editor key={service?.id ?? 'new'} service={service} onSaved={setSaved} />}
    </Page>
  )
}
