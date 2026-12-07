import { fetchList, localizationApi, useLocale, useServerList, type AdminLanguage, type ListQuery } from '@/shared'
import { AsteriskIcon, CheckCircleIcon, GlobeIcon, MinusCircleIcon, PencilSimpleIcon, PlusIcon, StarIcon, TrashIcon } from '@phosphor-icons/react'
import { useCallback, useState } from 'react'
import { toast } from 'sonner'
import { ConfirmDialog } from '@/components/app/ConfirmDialog'
import { DataTable } from '@/components/app/DataTable'
import { problemText } from '@/components/app/problem'
import { ProblemAlert } from '@/components/app/ProblemAlert'
import { Spinner } from '@/components/app/Spinner'
import { SelectInput, TextInput } from '@/components/fields'
import { ToneBadge } from '@/components/app/StatusBadges'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { Label } from '@/components/ui/label'
import { Switch } from '@/components/ui/switch'

const blank: AdminLanguage = { code: '', nativeName: '', englishName: '', dir: 'ltr', isEnabled: true, isRequired: false, isDefault: false, sortOrder: 10 }

function SwitchField({ id, label, hint, checked, onChange }: { id: string; label: string; hint: string; checked: boolean; onChange: (v: boolean) => void }) {
  return (
    <div className="flex items-start justify-between gap-4 rounded-lg border p-3">
      <div className="space-y-1">
        <Label htmlFor={id}>{label}</Label>
        <p className="text-xs text-muted-foreground">{hint}</p>
      </div>
      <Switch id={id} checked={checked} onCheckedChange={onChange} />
    </div>
  )
}

/** Enabled languages (Localization service): list, add, edit, delete (not the default). */
export function Languages({ canEdit }: { canEdit: boolean }) {
  const { t, formatNumber } = useLocale()
  // A genuinely tiny closed list: one page of up to 100 (prefix "lang." keeps it apart from the translations list in the URL).
  const fetcher = useCallback((query: ListQuery, signal: AbortSignal) => fetchList<AdminLanguage>('/localization/admin/languages', query, signal), [])
  const list = useServerList<AdminLanguage>(fetcher, { prefix: 'lang.', defaults: { sort: ['sortOrder'], pageSize: 100 } })
  const reload = list.reload
  const [editing, setEditing] = useState<{ isNew: boolean; value: AdminLanguage }>()
  const [deleting, setDeleting] = useState<AdminLanguage>()
  const [busy, setBusy] = useState(false)
  const [saveError, setSaveError] = useState<unknown>()

  // rules: one default; default is enabled + required; required implies enabled
  const set = (patch: Partial<AdminLanguage>) => {
    if (!editing) return
    const v = { ...editing.value, ...patch }
    if (v.isDefault) Object.assign(v, { isEnabled: true, isRequired: true })
    if (v.isRequired) v.isEnabled = true
    setEditing({ ...editing, value: v })
  }

  const save = async () => {
    if (!editing) return
    setBusy(true)
    setSaveError(undefined)
    try {
      await (editing.isNew ? localizationApi.createLanguage(editing.value) : localizationApi.updateLanguage(editing.value.code, editing.value))
      toast.success(t('toast.saved'))
      setEditing(undefined)
      reload()
    } catch (err) {
      setSaveError(err)
    } finally {
      setBusy(false)
    }
  }

  const remove = async () => {
    if (!deleting) return
    setBusy(true)
    try {
      await localizationApi.deleteLanguage(deleting.code)
      toast.success(t('toast.deleted', { name: deleting.englishName }))
      setDeleting(undefined)
      reload()
    } catch (err) {
      toast.error(problemText(err, t('common.errorTitle')))
    } finally {
      setBusy(false)
    }
  }

  return (
    <section aria-labelledby="l10n-languages" className="flex flex-col gap-4">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div>
          <h2 id="l10n-languages" className="text-base font-semibold">
            {t('l10n.languages')}
          </h2>
          <p className="text-sm text-muted-foreground">{t('l10n.languagesLead')}</p>
        </div>
        {canEdit && (
          <Button
            onClick={() => {
              setSaveError(undefined)
              setEditing({ isNew: true, value: { ...blank, sortOrder: (list.data?.totalCount ?? 0) + 1 } })
            }}
          >
            <PlusIcon aria-hidden="true" />
            {t('l10n.addLanguage')}
          </Button>
        )}
      </div>
      <DataTable
        id="languages"
        list={list}
        caption={t('l10n.languages')}
        noSearch
        columns={[
          {
            id: 'code',
            header: t('l10n.nativeName'),
            sortable: true,
            cell: (lang: AdminLanguage) => (
              <div className="min-w-0">
                <span className="block font-medium" lang={lang.code} dir={lang.dir === 'rtl' ? 'rtl' : 'ltr'}>
                  {lang.nativeName}
                </span>
                <span className="block font-mono text-xs text-muted-foreground" dir="ltr">
                  {lang.code} · {lang.englishName}
                </span>
              </div>
            ),
          },
          { id: 'dir', header: t('l10n.direction'), hideBelow: 'md', cell: (lang: AdminLanguage) => (lang.dir === 'rtl' ? t('l10n.rtl') : t('l10n.ltr')) },
          { id: 'sortOrder', header: t('catalog.order'), sortable: true, numeric: true, cell: (lang: AdminLanguage) => formatNumber(lang.sortOrder) },
          {
            id: 'state',
            header: t('catalog.state'),
            cell: (lang: AdminLanguage) => (
              <div className="flex flex-wrap gap-1">
                <ToneBadge tone={lang.isEnabled ? 'green' : 'slate'} icon={lang.isEnabled ? CheckCircleIcon : MinusCircleIcon} label={lang.isEnabled ? t('l10n.enabled') : t('l10n.disabled')} />
                {lang.isDefault && <ToneBadge tone="techblue" icon={StarIcon} label={t('l10n.default')} />}
                {lang.isRequired && <ToneBadge tone="gold" icon={AsteriskIcon} label={t('l10n.required')} />}
              </div>
            ),
          },
        ]}
        rowKey={(lang) => lang.code}
        filters={[
          { field: 'isEnabled', label: t('l10n.enabled'), kind: 'boolean' },
          { field: 'isRequired', label: t('l10n.required'), kind: 'boolean' },
        ]}
        rowActions={
          canEdit
            ? (lang) => [
                {
                  label: t('common.edit'),
                  icon: PencilSimpleIcon,
                  onSelect: () => {
                    setSaveError(undefined)
                    setEditing({ isNew: false, value: lang })
                  },
                },
                ...(!lang.isDefault && !lang.isRequired ? [{ label: t('common.remove'), icon: TrashIcon, destructive: true, separatorBefore: true, onSelect: () => setDeleting(lang) }] : []),
              ]
            : undefined
        }
        empty={{ icon: GlobeIcon, title: t('l10n.noLanguages') }}
      />

      <Dialog open={!!editing} onOpenChange={(o) => !o && !busy && setEditing(undefined)}>
        <DialogContent size="lg">
          {editing && (
            <form noValidate
              className="flex flex-col gap-4"
              onSubmit={(e) => {
                e.preventDefault()
                void save()
              }}
            >
              <DialogHeader>
                <DialogTitle>{editing.isNew ? t('l10n.addLanguage') : t('l10n.editLanguage')}</DialogTitle>
                <DialogDescription>{t('l10n.languageRules')}</DialogDescription>
              </DialogHeader>
              <ProblemAlert error={saveError} className="my-0" />
              <div className="grid gap-4 md:grid-cols-2">
                <TextInput id="lang-code" label={t('l10n.code')} hint={t('l10n.codeHint')} isRequired isReadonly={!editing.isNew} dir="ltr" value={editing.value.code} onChange={(code) => set({ code: code.toLowerCase() })} />
                <SelectInput
                  id="lang-dir"
                  label={t('l10n.direction')}
                  isRequired
                  value={editing.value.dir}
                  onChange={(v) => set({ dir: v === 'rtl' ? 'rtl' : 'ltr' })}
                  options={[
                    { value: 'ltr', label: t('l10n.ltr') },
                    { value: 'rtl', label: t('l10n.rtl') },
                  ]}
                />
                <TextInput id="lang-native" label={t('l10n.nativeName')} isRequired dir="auto" value={editing.value.nativeName} onChange={(nativeName) => set({ nativeName })} />
                <TextInput id="lang-english" label={t('l10n.englishName')} isRequired dir="ltr" value={editing.value.englishName} onChange={(englishName) => set({ englishName })} />
                <TextInput id="lang-order" label={t('catalog.order')} type="number" isRequired value={String(editing.value.sortOrder)} onChange={(v) => set({ sortOrder: Number(v) || 0 })} />
              </div>
              <div className="grid gap-3 md:grid-cols-3">
                <SwitchField id="lang-enabled" label={t('l10n.enabled')} hint={t('l10n.enabledHint')} checked={editing.value.isEnabled} onChange={(isEnabled) => set({ isEnabled, ...(isEnabled ? {} : { isRequired: false, isDefault: false }) })} />
                <SwitchField id="lang-required" label={t('l10n.required')} hint={t('l10n.requiredHint')} checked={editing.value.isRequired} onChange={(isRequired) => set({ isRequired, ...(isRequired ? {} : { isDefault: false }) })} />
                <SwitchField id="lang-default" label={t('l10n.default')} hint={t('l10n.defaultHint')} checked={editing.value.isDefault} onChange={(isDefault) => set({ isDefault })} />
              </div>
              <DialogFooter>
                <Button type="button" variant="outline" disabled={busy} onClick={() => setEditing(undefined)}>
                  {t('common.cancel')}
                </Button>
                <Button type="submit" disabled={busy}>
                  {busy && <Spinner />}
                  {t('common.save')}
                </Button>
              </DialogFooter>
            </form>
          )}
        </DialogContent>
      </Dialog>

      <ConfirmDialog
        open={!!deleting}
        onOpenChange={(o) => !o && setDeleting(undefined)}
        title={t('l10n.deleteLanguage')}
        description={t('l10n.deleteConfirm', { name: deleting?.englishName ?? '' })}
        confirmLabel={t('common.remove')}
        destructive
        busy={busy}
        onConfirm={() => void remove()}
      />
    </section>
  )
}
