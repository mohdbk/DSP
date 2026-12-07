import { ApiError, certificatesApi, fetchList, listQuery, useAsync, useLocale, useServerList, type CertificateTemplate, type ListQuery, type PageOrientation } from '@/shared'
import { ArrowSquareOutIcon, CopyIcon, EyeIcon, PencilSimpleIcon, PlusIcon, PowerIcon, SealCheckIcon } from '@phosphor-icons/react'
import { useCallback, useEffect, useRef, useState } from 'react'
import { toast } from 'sonner'
import { P } from '@/access/permissions'
import { useAccess } from '@/access/useAccess'
import { DataTable, type DataColumn, type FilterDef, type RowAction } from '@/components/app/DataTable'
import { DeactivateConfirm } from '@/components/app/DeactivateConfirm'
import { Page, PageHeader } from '@/components/app/Page'
import { Accordion, AccordionContent, AccordionItem, AccordionTrigger } from '@/components/ui/accordion'
import { registryAdminApi } from '../registry/api'
import { problemText } from '@/components/app/problem'
import { Spinner } from '@/components/app/Spinner'
import { ToneBadge } from '@/components/app/StatusBadges'
import { FieldShell, LField, SelectInput, TextInput } from '@/components/fields'
import { useEmptyL } from '@/components/useEmptyL'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { Textarea } from '@/components/ui/textarea'

const CODE = /^[a-z][a-z0-9]*(-[a-z0-9]+)*$/

/** Placeholders the server understands (Documents TemplateRenderer), grouped for the reference panel. */
const PLACEHOLDER_GROUPS: Array<{ key: string; items: string[] }> = [
  { key: 'certificate', items: ['certificate.number', 'certificate.verificationCode', 'certificate.issuedAt|date', 'certificate.title.en', 'certificate.title.ar', 'certificate.holderName.en', 'certificate.holderName.ar'] },
  {
    key: 'application',
    items: ['application.referenceNumber', 'application.serviceName.en', 'application.serviceName.ar', 'application.applicantName.en', 'application.applicantName.ar', 'application.organizationName.en', 'application.organizationName.ar', 'application.serviceCode'],
  },
  { key: 'item', items: ['item.number', 'item.typeName.en', 'item.typeName.ar', 'item.holderName.en', 'item.holderName.ar', 'item.issuedAt|date', 'item.expiresAt|date', 'item.status'] },
  { key: 'data', items: ['data.'] },
  { key: 'verification', items: ['qr', 'verifyUrl'] },
]

/** A minimal bilingual starting point for a new layout (inline styles only; no external resources). */
const STARTER_HTML = `<!doctype html>
<html><head><meta charset="utf-8"><style>
  body { margin: 0; font-family: 'Noto Sans', 'Noto Naskh Arabic', Arial, sans-serif; }
  .page { box-sizing: border-box; width: 210mm; height: 297mm; padding: 20mm; border: 5mm solid rgb(182, 138, 53); }
  .ar { direction: rtl; text-align: right; }
  .qr svg { width: 30mm; height: 30mm; }
</style></head>
<body><div class="page">
  <h1>{{certificate.title.en}}</h1>
  <h1 class="ar">{{certificate.title.ar}}</h1>
  <p>Certificate number / رقم الشهادة: {{certificate.number}}</p>
  <p>Issued to / صدرت إلى: {{application.applicantName.en}} — {{application.applicantName.ar}}</p>
  <p>Issued on / تاريخ الإصدار: {{certificate.issuedAt|date}}</p>
  <div class="qr">{{qr}}</div>
  <p>{{verifyUrl}}</p>
</div></body></html>
`

/** Creates or edits a layout: code, names, orientation, HTML with placeholders, and a PDF preview of the unsaved HTML. */
function LayoutDialog({ template, copyOf, onClose, onSaved, canEdit }: { template?: CertificateTemplate; copyOf?: CertificateTemplate; onClose: () => void; onSaved: () => void; canEdit: boolean }) {
  const { t } = useLocale()
  const emptyL = useEmptyL()
  const source = template ?? copyOf
  const [code, setCode] = useState(copyOf ? `${copyOf.code}-copy` : '')
  const [name, setName] = useState(source?.name ?? emptyL())
  const [orientation, setOrientation] = useState<PageOrientation>(source?.orientation ?? 'Portrait')
  const [html, setHtml] = useState(source?.html ?? STARTER_HTML)
  const [errors, setErrors] = useState<Record<string, string>>({})
  const [busy, setBusy] = useState<'save' | 'preview'>()
  const [previewUrl, setPreviewUrl] = useState<string>()
  const [previewError, setPreviewError] = useState<string>()
  const textarea = useRef<HTMLTextAreaElement>(null)
  const readOnly = !canEdit

  useEffect(() => () => {
    if (previewUrl) URL.revokeObjectURL(previewUrl)
  }, [previewUrl])

  const fieldErrors = (err: unknown) => {
    const fields = err instanceof ApiError ? err.problem.errors : undefined
    if (fields) setErrors(Object.fromEntries(Object.entries(fields).map(([k, v]) => [k.charAt(0).toLowerCase() + k.slice(1), v[0]])))
  }

  const insert = (placeholder: string) => {
    if (readOnly) return
    const token = `{{${placeholder}}}`
    const el = textarea.current
    const start = el?.selectionStart ?? html.length
    const end = el?.selectionEnd ?? html.length
    const next = html.slice(0, start) + token + html.slice(end)
    setHtml(next)
    requestAnimationFrame(() => {
      if (!el) return
      el.focus()
      // Inside "{{data.}}" place the cursor before the closing braces so the field path can be typed.
      const caret = placeholder.endsWith('.') ? start + token.length - 2 : start + token.length
      el.setSelectionRange(caret, caret)
    })
  }

  // Preview: renders the unsaved layout on the server; re-renders by itself shortly after typing stops.
  const requestId = useRef(0)
  const preview = useCallback(async () => {
    const id = ++requestId.current
    setBusy((b) => b ?? 'preview')
    setPreviewError(undefined)
    try {
      const blob = await certificatesApi.preview({ name, html, orientation })
      if (id !== requestId.current) return
      setPreviewUrl(URL.createObjectURL(blob))
      setErrors((e) => (e.html ? { ...e, html: '' } : e))
    } catch (err) {
      if (id !== requestId.current) return
      fieldErrors(err)
      setPreviewError(problemText(err, t('common.errorTitle')))
    } finally {
      if (id === requestId.current) setBusy((b) => (b === 'preview' ? undefined : b))
    }
    // fieldErrors only sets state
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [name, html, orientation, t])
  useEffect(() => {
    if (readOnly) return
    const timer = setTimeout(() => void preview(), 1200)
    return () => clearTimeout(timer)
  }, [preview, readOnly])

  const save = async () => {
    const key = template?.code ?? code
    if (!template && !CODE.test(code)) {
      setErrors({ code: t('certLayouts.codeInvalid') })
      return
    }
    setBusy('save')
    setErrors({})
    try {
      await certificatesApi.saveTemplate(key, { name, html, orientation })
      toast.success(t('certLayouts.saved', { code: key }))
      onSaved()
      onClose()
    } catch (err) {
      fieldErrors(err)
      toast.error(problemText(err, t('common.errorTitle')))
    } finally {
      setBusy(undefined)
    }
  }

  return (
    <Dialog open onOpenChange={(open) => !open && busy !== 'save' && onClose()}>
      <DialogContent size="full" className="flex flex-col gap-4 overflow-hidden p-4 sm:p-6">
        <DialogHeader>
          <DialogTitle>{template ? t('certLayouts.editTitle', { code: template.code }) : t('certLayouts.newTitle')}</DialogTitle>
          <DialogDescription>{t('certLayouts.editDescription')}</DialogDescription>
        </DialogHeader>
        <div className="grid gap-4 md:grid-cols-3">
          {!template && <TextInput id="cl-code" label={t('certLayouts.code')} hint={t('certLayouts.codeHint')} isRequired value={code} onChange={(v) => setCode(v.trim())} error={errors.code} dir="ltr" isReadonly={readOnly} />}
          <div className={template ? 'md:col-span-2' : ''}>
            <LField id="cl-name" label={t('certLayouts.name')} isRequired value={name} onChange={setName} showErrors={!!errors.name} errors={errors.name ? { en: errors.name } : undefined} />
          </div>
          <SelectInput
            id="cl-orientation"
            label={t('certLayouts.orientation')}
            value={orientation}
            onChange={(v) => setOrientation(v as PageOrientation)}
            options={[
              { value: 'Portrait', label: t('certLayouts.portrait') },
              { value: 'Landscape', label: t('certLayouts.landscape') },
            ]}
            error={errors.orientation}
            isDisabled={readOnly}
          />
        </div>
        <div className="grid min-h-0 flex-1 gap-4 lg:grid-cols-2">
          <div className="flex min-h-0 min-w-0 flex-col gap-3">
            <Accordion type="single" collapsible className="rounded-lg border px-3">
              <AccordionItem value="placeholders" className="border-b-0">
                <AccordionTrigger className="py-2 text-sm">{t('certLayouts.placeholders')}</AccordionTrigger>
                <AccordionContent className="flex max-h-48 flex-col gap-2 overflow-y-auto">
                  <p className="text-xs text-muted-foreground">{t('certLayouts.placeholdersHint')}</p>
                  {PLACEHOLDER_GROUPS.map((g) => (
                    <div key={g.key} className="flex flex-col gap-1">
                      <span className="text-xs font-medium text-muted-foreground">{t(`certLayouts.group.${g.key}`)}</span>
                      <div className="flex flex-wrap gap-1" dir="ltr">
                        {g.items.map((p) => (
                          <Button key={p} type="button" size="sm" variant="outline" className="h-7 px-2 font-mono text-xs" disabled={readOnly} onClick={() => insert(p)}>
                            {`{{${p}${p.endsWith('.') ? '…' : ''}}}`}
                          </Button>
                        ))}
                      </div>
                    </div>
                  ))}
                </AccordionContent>
              </AccordionItem>
            </Accordion>
            <FieldShell id="cl-html" label={t('certLayouts.html')} hint={t('certLayouts.htmlHint')} error={errors.html || undefined} isRequired className="min-h-0 flex-1">
              <Textarea
                id="cl-html"
                ref={textarea}
                value={html}
                readOnly={readOnly}
                dir="ltr"
                spellCheck={false}
                aria-invalid={!!errors.html || undefined}
                className="field-sizing-fixed min-h-64 flex-1 resize-none overflow-auto font-mono text-xs leading-relaxed whitespace-pre"
                onChange={(e) => setHtml(e.target.value)}
              />
            </FieldShell>
          </div>
          <section aria-labelledby="cl-preview" className="flex min-h-80 min-w-0 flex-col gap-2 rounded-lg border bg-muted/30 p-3">
            <div className="flex flex-wrap items-center justify-between gap-2">
              <h3 id="cl-preview" className="flex items-center gap-2 text-sm font-medium">
                {t('certLayouts.preview')}
                {busy === 'preview' ? (
                  <span className="flex items-center gap-1 text-xs font-normal text-muted-foreground" aria-live="polite">
                    <Spinner /> {t('certLayouts2.rendering')}
                  </span>
                ) : (
                  previewUrl && !readOnly && <span className="text-xs font-normal text-muted-foreground">{t('certLayouts2.auto')}</span>
                )}
              </h3>
              <div className="flex items-center gap-2">
                {previewUrl && (
                  <Button asChild size="sm" variant="ghost">
                    <a href={previewUrl} target="_blank" rel="noopener noreferrer">
                      <ArrowSquareOutIcon aria-hidden="true" />
                      {t('certLayouts.openPreview')}
                    </a>
                  </Button>
                )}
                {!readOnly && (
                  <Button type="button" size="sm" variant="outline" onClick={() => void preview()} disabled={!!busy}>
                    <EyeIcon aria-hidden="true" />
                    {t('certLayouts.renderPreview')}
                  </Button>
                )}
              </div>
            </div>
            {previewError && <p className="text-xs font-medium text-destructive">{previewError}</p>}
            {previewUrl ? (
              <iframe title={t('certLayouts.preview')} src={previewUrl} className="w-full flex-1 rounded border bg-background" />
            ) : (
              <p className="m-auto max-w-xs text-center text-sm text-muted-foreground">{readOnly ? t('certLayouts2.readOnlyPreview') : t('certLayouts.previewHint')}</p>
            )}
          </section>
        </div>
        <DialogFooter>
          <Button variant="outline" onClick={onClose} disabled={busy === 'save'}>
            {canEdit ? t('common.cancel') : t('common.close')}
          </Button>
          {canEdit && (
            <Button onClick={() => void save()} disabled={busy === 'save'}>
              {busy === 'save' && <Spinner />}
              {t('common.save')}
            </Button>
          )}
        </DialogFooter>
      </DialogContent>
    </Dialog>
  )
}

/** Certificate layouts: HTML with placeholders, rendered to PDF when certificates are issued. */
export default function CertificateLayoutsPage() {
  const { t, l, formatDateTime } = useLocale()
  const { has } = useAccess()
  const canEdit = has(P.certificatesManage)
  const fetcher = useCallback((query: ListQuery, signal: AbortSignal) => fetchList<CertificateTemplate>('/documents/admin/certificate-templates', query, signal), [])
  const list = useServerList<CertificateTemplate>(fetcher, { defaults: { sort: ['code'], facets: ['isActive'] } })
  const [editing, setEditing] = useState<{ template?: CertificateTemplate; copyOf?: CertificateTemplate }>()
  const [toggling, setToggling] = useState<string>()
  const [confirming, setConfirming] = useState<CertificateTemplate>()
  // Record types that issue this layout with every issue/renewal (shown in the deactivation warning).
  const recordTypes = useAsync(
    (signal) =>
      confirming ? registryAdminApi.itemTypesPage(listQuery({ filters: { certificateTemplateCode: [confirming.code] }, pageSize: 50 }), signal).then((r) => r.items) : Promise.resolve([]),
    `layout-record-types:${confirming?.code ?? '-'}`,
  )

  const toggle = async (x: CertificateTemplate) => {
    setToggling(x.code)
    try {
      await certificatesApi.setTemplateActive(x.code, !x.isActive)
      toast.success(x.isActive ? t('certLayouts.deactivated', { code: x.code }) : t('certLayouts.activated', { code: x.code }))
      setConfirming(undefined)
      list.reload()
    } catch (err) {
      toast.error(problemText(err, t('common.errorTitle')))
    } finally {
      setToggling(undefined)
    }
  }

  const add = canEdit && (
    <Button onClick={() => setEditing({})}>
      <PlusIcon aria-hidden="true" />
      {t('certLayouts.add')}
    </Button>
  )
  const filters: FilterDef[] = [
    { field: 'isActive', label: t('certLayouts.state'), kind: 'select', facet: true, options: [{ value: 'true', label: t('certLayouts.active') }, { value: 'false', label: t('certLayouts.inactive') }] },
  ]
  const columns: DataColumn<CertificateTemplate>[] = [
    {
      id: 'code',
      header: t('certLayouts.name'),
      sortable: true,
      cell: (x) => (
        <div className="min-w-0">
          <Button variant="link" className="h-auto p-0 font-medium text-foreground" onClick={() => setEditing({ template: x })}>
            {l(x.name) || x.code}
          </Button>
          <span dir="ltr" className="block font-mono text-xs text-muted-foreground">
            {x.code} · v{x.version}
          </span>
        </div>
      ),
    },
    { id: 'orientation', header: t('certLayouts.orientation'), hideBelow: 'md', cell: (x) => (x.orientation === 'Landscape' ? t('certLayouts.landscape') : t('certLayouts.portrait')) },
    { id: 'isActive', header: t('certLayouts.state'), cell: (x) => <ToneBadge tone={x.isActive ? 'green' : 'slate'} label={x.isActive ? t('certLayouts.active') : t('certLayouts.inactive')} /> },
    { id: 'updatedAt', header: t('certLayouts.updated'), sortable: true, hideBelow: 'md', cell: (x) => <span className="text-xs text-muted-foreground">{`${formatDateTime(x.updatedAt)} · ${x.updatedBy}`}</span> },
  ]
  const rowActions = (x: CertificateTemplate): RowAction[] => [
    { label: canEdit ? t('certLayouts.edit') : t('certLayouts.view'), icon: canEdit ? PencilSimpleIcon : EyeIcon, onSelect: () => setEditing({ template: x }) },
    ...(canEdit
      ? [
          { label: t('certLayouts.copy'), icon: CopyIcon, onSelect: () => setEditing({ copyOf: x }) },
          x.isActive
            ? { label: t('certLayouts.deactivate'), icon: PowerIcon, destructive: true, separatorBefore: true, onSelect: () => setConfirming(x) }
            : { label: t('certLayouts.activate'), icon: PowerIcon, separatorBefore: true, disabled: toggling === x.code, onSelect: () => void toggle(x) },
        ]
      : []),
  ]

  return (
    <Page>
      <PageHeader title={t('certLayouts.title')} description={t('certLayouts.lead')} actions={add} />
      <DataTable
        id="certificate-layouts"
        list={list}
        caption={t('certLayouts.title')}
        columns={columns}
        rowKey={(x) => x.code}
        filters={filters}
        rowActions={rowActions}
        empty={{ icon: SealCheckIcon, title: t('certLayouts.empty'), description: t('certLayouts.emptyHint'), action: add || undefined }}
      />
      {editing && <LayoutDialog template={editing.template} copyOf={editing.copyOf} canEdit={canEdit} onClose={() => setEditing(undefined)} onSaved={list.reload} />}
      <DeactivateConfirm
        target={confirming ? { code: confirming.code, name: l(confirming.name) || confirming.code } : null}
        by="certificateTemplate"
        extra={(recordTypes.data ?? []).map((rt) => ({ key: rt.code, label: t('certLayouts2.recordType', { name: l(rt.name) || rt.code }), href: '/registry/item-types' }))}
        busy={!!confirming && toggling === confirming.code}
        onConfirm={() => confirming && void toggle(confirming)}
        onCancel={() => setConfirming(undefined)}
      />
    </Page>
  )
}
