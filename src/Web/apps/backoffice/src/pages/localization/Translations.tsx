import { fetchList, localizationApi, useAsync, useLocale, useServerList, type ListQuery, type TranslationItem } from '@/shared'
import { DownloadSimpleIcon, FloppyDiskIcon, TrashIcon, TranslateIcon, UploadSimpleIcon } from '@phosphor-icons/react'
import { useCallback, useRef, useState } from 'react'
import { toast } from 'sonner'
import { ConfirmDialog } from '@/components/app/ConfirmDialog'
import { DataTable } from '@/components/app/DataTable'
import { FormSection, TableCard } from '@/components/app/Page'
import { problemText } from '@/components/app/problem'
import { ProblemAlert } from '@/components/app/ProblemAlert'
import { Spinner } from '@/components/app/Spinner'
import { SelectInput } from '@/components/fields'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { Progress } from '@/components/ui/progress'
import { Skeleton } from '@/components/ui/skeleton'
import { Table, TableBody, TableCaption, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { Textarea } from '@/components/ui/textarea'
import { Tooltip, TooltipContent, TooltipTrigger } from '@/components/ui/tooltip'
import { cn } from '@/lib/utils'

/** UI string namespaces; `notifications` holds the notification templates ({reference}, {service}, {note}). */
const NAMESPACES = ['shared', 'portal', 'backoffice', 'notifications']

/** One key's values, edited inline (one DataTable cell): a text area per language, save and remove. */
function TranslationEditor({ item, canEdit, onChanged }: { item: TranslationItem; canEdit: boolean; onChanged: () => void }) {
  const { t, languages, requiredLanguages } = useLocale()
  const [values, setValues] = useState<Record<string, string>>(item.values)
  const [busy, setBusy] = useState<'save' | 'delete'>()
  const [confirmDelete, setConfirmDelete] = useState(false)
  const [error, setError] = useState<unknown>()
  const dirty = languages.some((x) => (values[x.code] ?? '') !== (item.values[x.code] ?? ''))

  const act = async (kind: 'save' | 'delete') => {
    setBusy(kind)
    setError(undefined)
    try {
      if (kind === 'save') await localizationApi.saveTranslation(item.namespace, item.key, values)
      else await localizationApi.deleteTranslation(item.namespace, item.key)
      toast.success(kind === 'save' ? t('toast.saved') : t('toast.deleted', { name: item.key }))
      onChanged()
    } catch (err) {
      setError(err)
      toast.error(problemText(err, t('common.errorTitle')))
    } finally {
      setBusy(undefined)
      setConfirmDelete(false)
    }
  }

  return (
    <div className={cn('flex flex-col gap-3 rounded-md lg:flex-row lg:items-start', dirty && 'bg-brand-soft/50 p-2 dark:bg-brand-soft')}>
      <div className="min-w-0 flex-1 whitespace-normal">
        <div className={cn('grid gap-3', languages.length > 1 && 'lg:grid-cols-2')}>
          {languages.map((lang) => {
            const id = `tr-${item.namespace}-${item.key}-${lang.code}`
            const missing = !(values[lang.code] ?? '').trim()
            return (
              <div key={lang.code} className="flex flex-col gap-1.5">
                <Label htmlFor={id} className="text-xs">
                  {lang.nativeName}
                  {requiredLanguages.includes(lang.code) && missing && (
                    <Badge variant="red" className="ms-1">
                      {t('l10n.missing')}
                    </Badge>
                  )}
                </Label>
                <Textarea
                  id={id}
                  lang={lang.code}
                  dir={lang.dir}
                  rows={1}
                  readOnly={!canEdit}
                  value={values[lang.code] ?? ''}
                  className="min-h-9 text-sm"
                  onChange={(e) => setValues((prev) => ({ ...prev, [lang.code]: e.target.value }))}
                />
              </div>
            )
          })}
        </div>
        <ProblemAlert error={error} className="mb-0" />
      </div>
      <div className="shrink-0">
        {canEdit && (
          <div className="flex items-center justify-end gap-1 lg:pt-5">
            <Button size="sm" variant={dirty ? 'default' : 'outline'} disabled={!dirty || !!busy} onClick={() => void act('save')}>
              {busy === 'save' ? <Spinner /> : <FloppyDiskIcon aria-hidden="true" />}
              {t('common.save')}
            </Button>
            <Tooltip>
              <TooltipTrigger asChild>
                <Button size="icon-sm" variant="ghost" className="text-muted-foreground hover:bg-destructive/10 hover:text-destructive" disabled={!!busy} aria-label={`${t('common.remove')}: ${item.key}`} onClick={() => setConfirmDelete(true)}>
                  {busy === 'delete' ? <Spinner /> : <TrashIcon aria-hidden="true" />}
                </Button>
              </TooltipTrigger>
              <TooltipContent>{t('common.remove')}</TooltipContent>
            </Tooltip>
            <ConfirmDialog
              open={confirmDelete}
              onOpenChange={setConfirmDelete}
              title={t('l10n.deleteKey')}
              description={t('l10n.deleteKeyConfirm', { key: `${item.namespace}:${item.key}` })}
              confirmLabel={t('common.remove')}
              destructive
              busy={busy === 'delete'}
              onConfirm={() => void act('delete')}
            />
          </div>
        )}
      </div>
    </div>
  )
}

/** Translations: progress per namespace × language, namespace / search / missing filters, inline editing per language, export/import. */
export function Translations({ canEdit }: { canEdit: boolean }) {
  const { t, languages, formatNumber, formatDateTime } = useLocale()
  const fetcher = useCallback((query: ListQuery, signal: AbortSignal) => fetchList<TranslationItem>('/localization/admin/translations', query, signal), [])
  const list = useServerList<TranslationItem>(fetcher, { defaults: { sort: ['namespace', 'key'], pageSize: 25, facets: ['namespace'] } })
  const stats = useAsync((signal) => localizationApi.stats(signal), 'l10n-stats')
  const [ioNs, setIoNs] = useState(NAMESPACES[0])
  const [ioLang, setIoLang] = useState(languages[0]?.code ?? 'ar')
  const [ioBusy, setIoBusy] = useState<'export' | 'import'>()
  const fileRef = useRef<HTMLInputElement>(null)

  const exportJson = async () => {
    setIoBusy('export')
    try {
      const data = await localizationApi.exportTranslations(ioNs, ioLang)
      const url = URL.createObjectURL(new Blob([JSON.stringify(data, null, 2)], { type: 'application/json' }))
      const a = document.createElement('a')
      a.href = url
      a.download = `${ioNs}.${ioLang}.json`
      a.click()
      setTimeout(() => URL.revokeObjectURL(url), 10_000)
      toast.success(t('l10n.exported', { file: `${ioNs}.${ioLang}.json` }))
    } catch (err) {
      toast.error(problemText(err, t('common.errorTitle')))
    } finally {
      setIoBusy(undefined)
    }
  }

  const importJson = async (file: File | undefined) => {
    if (!file) return
    setIoBusy('import')
    try {
      const data = JSON.parse(await file.text()) as Record<string, string>
      await localizationApi.importTranslations(ioNs, ioLang, data)
      toast.success(t('l10n.imported', { file: file.name }))
      list.reload()
      stats.reload()
    } catch (err) {
      toast.error(problemText(err, t('common.errorTitle')))
    } finally {
      setIoBusy(undefined)
      if (fileRef.current) fileRef.current.value = ''
    }
  }

  const refresh = () => {
    list.reload()
    stats.reload()
  }

  return (
    <section aria-labelledby="l10n-translations" className="flex flex-col gap-6">
      <h2 id="l10n-translations" className="sr-only">
        {t('l10n.translations')}
      </h2>

      <FormSection title={t('l10n.progress')}>
        {stats.loading && !stats.data && <Skeleton className="h-24 w-full" />}
        {stats.data && stats.data.length > 0 && (
          <TableCard>
            <Table>
              <TableCaption className="sr-only">{t('l10n.progress')}</TableCaption>
              <TableHeader>
                <TableRow className="hover:bg-transparent">
                  <TableHead>{t('l10n.namespace')}</TableHead>
                  {languages.map((lang) => (
                    <TableHead key={lang.code}>{lang.nativeName}</TableHead>
                  ))}
                </TableRow>
              </TableHeader>
              <TableBody>
                {stats.data.map((s) => (
                  <TableRow key={s.namespace}>
                    <TableCell className="font-mono text-xs" dir="ltr">
                      {s.namespace}
                      <span className="ms-2 text-muted-foreground">({formatNumber(s.totalKeys)})</span>
                    </TableCell>
                    {languages.map((lang) => {
                      const done = s.translatedByLanguage[lang.code] ?? 0
                      const pct = s.totalKeys ? Math.round((done / s.totalKeys) * 100) : 100
                      return (
                        <TableCell key={lang.code} className="min-w-40">
                          <div className="flex items-center gap-2">
                            <Progress value={pct} className="h-2 flex-1" aria-label={`${s.namespace} · ${lang.englishName}: ${pct}%`} />
                            <Button
                              variant="link"
                              size="xs"
                              className={cn('h-auto px-0 tabular-nums', pct < 100 ? 'text-warning' : 'text-muted-foreground')}
                              disabled={pct >= 100}
                              title={t('l10n.showMissing')}
                              onClick={() => {
                                list.setQuery({ filters: { namespace: [s.namespace], missing: [lang.code] } })
                              }}
                            >
                              {formatNumber(done)}/{formatNumber(s.totalKeys)}
                            </Button>
                          </div>
                        </TableCell>
                      )
                    })}
                  </TableRow>
                ))}
              </TableBody>
            </Table>
          </TableCard>
        )}
      </FormSection>

      <DataTable
        id="translations"
        list={list}
        caption={t('l10n.translations')}
        searchLabel={t('l10n.searchPlaceholder')}
        columns={[
          {
            id: 'key',
            header: t('l10n.key'),
            sortable: true,
            className: 'w-64 align-top whitespace-normal',
            cell: (item: TranslationItem) => (
              <>
                <Badge variant="outline" dir="ltr">
                  {item.namespace}
                </Badge>
                <span className="mt-1 block font-mono text-xs break-all" dir="ltr">
                  {item.key}
                </span>
                {item.updatedAt && <span className="mt-1 block text-xs text-muted-foreground">{[formatDateTime(item.updatedAt), item.updatedBy].filter(Boolean).join(' · ')}</span>}
              </>
            ),
          },
          {
            id: 'values',
            header: t('l10n.values'),
            className: 'align-top whitespace-normal',
            cell: (item: TranslationItem) => <TranslationEditor key={`${item.namespace}/${item.key}/${item.updatedAt ?? ''}`} item={item} canEdit={canEdit} onChanged={refresh} />,
          },
        ]}
        rowKey={(item) => `${item.namespace}/${item.key}`}
        filters={[
          { field: 'namespace', label: t('l10n.namespace'), kind: 'select', facet: true, options: NAMESPACES.map((n) => ({ value: n, label: n })) },
          { field: 'missing', label: t('l10n.missingIn'), kind: 'select', options: languages.map((x) => ({ value: x.code, label: x.nativeName })) },
        ]}
        empty={{ icon: TranslateIcon, title: t('l10n.noKeys') }}
      />

      <FormSection title={t('l10n.exportImport')} description={t('l10n.exportImportLead')}>
        <div className="grid gap-4 md:grid-cols-2">
          <SelectInput id="io-ns" label={t('l10n.namespace')} isRequired value={ioNs} onChange={setIoNs} options={NAMESPACES.map((n) => ({ value: n, label: n }))} />
          <SelectInput id="io-lang" label={t('l10n.language')} isRequired value={ioLang} onChange={setIoLang} options={languages.map((x) => ({ value: x.code, label: x.nativeName }))} />
        </div>
        <div className="flex flex-wrap items-center gap-3">
          <Button variant="outline" disabled={!!ioBusy} onClick={() => void exportJson()}>
            {ioBusy === 'export' ? <Spinner /> : <DownloadSimpleIcon aria-hidden="true" />}
            {t('l10n.export')}
          </Button>
          {canEdit && (
            <>
              <Input ref={fileRef} id="io-file" type="file" accept=".json,application/json" className="sr-only" tabIndex={-1} onChange={(e) => void importJson(e.target.files?.[0])} />
              <Button variant="outline" disabled={!!ioBusy} onClick={() => fileRef.current?.click()}>
                {ioBusy === 'import' ? <Spinner /> : <UploadSimpleIcon aria-hidden="true" />}
                {t('l10n.import')}
              </Button>
            </>
          )}
        </div>
      </FormSection>
    </section>
  )
}
