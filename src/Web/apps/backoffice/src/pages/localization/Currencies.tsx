import { fetchList, loadCurrencyConfig, localizationApi, problemFieldErrors, useLocale, useServerList, type AdminCurrency, type ListQuery } from '@/shared'
import { CheckCircleIcon, CoinsIcon, MinusCircleIcon, PencilSimpleIcon, PlusIcon, StarIcon, TrashIcon } from '@phosphor-icons/react'
import { useCallback, useState } from 'react'
import { toast } from 'sonner'
import { ConfirmDialog } from '@/components/app/ConfirmDialog'
import { DataTable } from '@/components/app/DataTable'
import { problemText } from '@/components/app/problem'
import { ProblemAlert } from '@/components/app/ProblemAlert'
import { Spinner } from '@/components/app/Spinner'
import { ToneBadge } from '@/components/app/StatusBadges'
import { LField, TextInput } from '@/components/fields'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { Label } from '@/components/ui/label'
import { Switch } from '@/components/ui/switch'

const blank: AdminCurrency = { code: '', names: {}, units: {}, symbol: null, decimals: 2, isEnabled: true, isDefault: false, sortOrder: 10 }

/**
 * Currencies amounts can be shown in (Localization service): list, add, edit, delete (not the default). Every amount in
 * the portal and back office is formatted from these settings: the unit per language and the decimals.
 */
export function Currencies({ canEdit }: { canEdit: boolean }) {
  const { t, l, formatNumber, money, languages } = useLocale()
  const fetcher = useCallback((query: ListQuery, signal: AbortSignal) => fetchList<AdminCurrency>('/localization/admin/currencies', query, signal), [])
  const list = useServerList<AdminCurrency>(fetcher, { prefix: 'cur.', defaults: { sort: ['sortOrder'], pageSize: 100 } })
  const [editing, setEditing] = useState<{ isNew: boolean; value: AdminCurrency }>()
  const [deleting, setDeleting] = useState<AdminCurrency>()
  const [busy, setBusy] = useState(false)
  const [saveError, setSaveError] = useState<unknown>()
  const fieldErrors = problemFieldErrors(saveError)
  /** Server errors of a field given per language ("names/ar"), for the inputs of each language. */
  const langErrors = (field: string) => Object.fromEntries(languages.map((x) => [x.code, fieldErrors[`${field}/${x.code}`]]))

  const set = (patch: Partial<AdminCurrency>) => {
    if (!editing) return
    const v = { ...editing.value, ...patch }
    if (v.isDefault) v.isEnabled = true
    setEditing({ ...editing, value: v })
  }

  /** Saved settings apply to this tab at once; other open tabs pick them up when reloaded. */
  const refresh = () => {
    list.reload()
    void loadCurrencyConfig()
  }

  const save = async () => {
    if (!editing) return
    setBusy(true)
    setSaveError(undefined)
    try {
      const saved = await (editing.isNew ? localizationApi.createCurrency(editing.value) : localizationApi.updateCurrency(editing.value.code, editing.value))
      toast.success(t('toast.saved', { name: saved.code }))
      setEditing(undefined)
      refresh()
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
      await localizationApi.deleteCurrency(deleting.code)
      toast.success(t('toast.deleted', { name: deleting.code }))
      setDeleting(undefined)
      refresh()
    } catch (err) {
      toast.error(problemText(err, t('common.errorTitle')))
    } finally {
      setBusy(false)
    }
  }

  return (
    <section aria-labelledby="l10n-currencies" className="flex flex-col gap-4">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div>
          <h2 id="l10n-currencies" className="text-base font-semibold">
            {t('currencies.title')}
          </h2>
          <p className="text-sm text-muted-foreground">{t('currencies.lead')}</p>
        </div>
        {canEdit && (
          <Button
            onClick={() => {
              setSaveError(undefined)
              setEditing({ isNew: true, value: { ...blank, sortOrder: (list.data?.totalCount ?? 0) + 1 } })
            }}
          >
            <PlusIcon aria-hidden="true" />
            {t('currencies.add')}
          </Button>
        )}
      </div>
      <DataTable
        id="currencies"
        list={list}
        caption={t('currencies.title')}
        noSearch
        columns={[
          {
            id: 'code',
            header: t('currencies.currency'),
            sortable: true,
            cell: (c: AdminCurrency) => (
              <div className="min-w-0">
                <span className="block font-medium">{l(c.names) || c.code}</span>
                <span className="block font-mono text-xs text-muted-foreground" dir="ltr">
                  {c.code}
                </span>
              </div>
            ),
          },
          // How 1,500 reads with this currency in the current language.
          { id: 'example', header: t('currencies.example'), hideBelow: 'md', cell: (c: AdminCurrency) => <span className="tabular-nums">{money(1500.5, c.code)}</span> },
          { id: 'decimals', header: t('currencies.decimals'), numeric: true, hideBelow: 'md', cell: (c: AdminCurrency) => formatNumber(c.decimals) },
          { id: 'sortOrder', header: t('catalog.order'), sortable: true, numeric: true, cell: (c: AdminCurrency) => formatNumber(c.sortOrder) },
          {
            id: 'state',
            header: t('catalog.state'),
            cell: (c: AdminCurrency) => (
              <div className="flex flex-wrap gap-1">
                <ToneBadge tone={c.isEnabled ? 'green' : 'slate'} icon={c.isEnabled ? CheckCircleIcon : MinusCircleIcon} label={c.isEnabled ? t('l10n.enabled') : t('l10n.disabled')} />
                {c.isDefault && <ToneBadge tone="techblue" icon={StarIcon} label={t('l10n.default')} />}
              </div>
            ),
          },
        ]}
        rowKey={(c) => c.code}
        filters={[{ field: 'isEnabled', label: t('l10n.enabled'), kind: 'boolean' }]}
        rowActions={
          canEdit
            ? (c) => [
                {
                  label: t('common.edit'),
                  icon: PencilSimpleIcon,
                  onSelect: () => {
                    setSaveError(undefined)
                    setEditing({ isNew: false, value: c })
                  },
                },
                ...(!c.isDefault ? [{ label: t('common.remove'), icon: TrashIcon, destructive: true, separatorBefore: true, onSelect: () => setDeleting(c) }] : []),
              ]
            : undefined
        }
        empty={{ icon: CoinsIcon, title: t('currencies.none') }}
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
                <DialogTitle>{editing.isNew ? t('currencies.add') : t('currencies.edit')}</DialogTitle>
                <DialogDescription>{t('currencies.rules')}</DialogDescription>
              </DialogHeader>
              <ProblemAlert
                error={saveError}
                focus
                className="my-0"
                fields={{
                  code: { label: t('currencies.code'), id: 'cur-code' },
                  decimals: { label: t('currencies.decimals'), id: 'cur-decimals' },
                  names: { label: t('currencies.names'), id: 'cur-names' },
                  units: { label: t('currencies.units'), id: 'cur-units' },
                  symbol: { label: t('currencies.symbol'), id: 'cur-symbol' },
                  isEnabled: { label: t('l10n.enabled'), id: 'cur-enabled' },
                  isDefault: { label: t('l10n.default'), id: 'cur-default' },
                }}
              />
              <div className="grid gap-4 md:grid-cols-3">
                <TextInput
                  id="cur-code"
                  label={t('currencies.code')}
                  hint={t('currencies.codeHint')}
                  isRequired
                  isReadonly={!editing.isNew}
                  dir="ltr"
                  value={editing.value.code}
                  onChange={(code) => set({ code: code.toUpperCase().replace(/[^A-Z]/g, '').slice(0, 3) })}
                  error={fieldErrors.code}
                />
                <TextInput
                  id="cur-decimals"
                  label={t('currencies.decimals')}
                  hint={t('currencies.decimalsHint')}
                  type="number"
                  isRequired
                  value={String(editing.value.decimals)}
                  onChange={(v) => set({ decimals: Number(v) || 0 })}
                  error={fieldErrors.decimals}
                />
                <TextInput id="cur-order" label={t('catalog.order')} type="number" isRequired value={String(editing.value.sortOrder)} onChange={(v) => set({ sortOrder: Number(v) || 0 })} />
              </div>
              <LField id="cur-names" label={t('currencies.names')} hint={t('currencies.namesHint')} isRequired value={editing.value.names} onChange={(names) => set({ names })} errors={langErrors('names')} error={fieldErrors.names} />
              <LField id="cur-units" label={t('currencies.units')} hint={t('currencies.unitsHint')} value={editing.value.units} onChange={(units) => set({ units })} errors={langErrors('units')} error={fieldErrors.units} />
              <div className="grid gap-4 md:grid-cols-3">
                <TextInput
                  id="cur-symbol"
                  label={t('currencies.symbol')}
                  value={editing.value.symbol ?? ''}
                  onChange={(symbol) => set({ symbol: symbol || null })}
                  error={fieldErrors.symbol}
                  className="dsp-symbol-input"
                />
                <p className="self-end text-xs text-muted-foreground md:col-span-2 md:pb-2">{t('currencies.symbolHint')}</p>
              </div>
              <div className="grid gap-3 md:grid-cols-2">
                <SwitchRow id="cur-enabled" label={t('l10n.enabled')} hint={t('currencies.enabledHint')} checked={editing.value.isEnabled} onChange={(isEnabled) => set({ isEnabled, ...(isEnabled ? {} : { isDefault: false }) })} />
                <SwitchRow id="cur-default" label={t('l10n.default')} hint={t('currencies.defaultHint')} checked={editing.value.isDefault} onChange={(isDefault) => set({ isDefault })} />
              </div>
              {(fieldErrors.isDefault || fieldErrors.isEnabled) && <p className="text-sm text-destructive">{fieldErrors.isDefault ?? fieldErrors.isEnabled}</p>}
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
        title={t('currencies.deleteTitle')}
        description={t('currencies.deleteConfirm', { code: deleting?.code ?? '' })}
        confirmLabel={t('common.remove')}
        destructive
        busy={busy}
        onConfirm={() => void remove()}
      />
    </section>
  )
}

function SwitchRow({ id, label, hint, checked, onChange }: { id: string; label: string; hint: string; checked: boolean; onChange: (v: boolean) => void }) {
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
