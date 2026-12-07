import { accessApi, useLocale, type Permission, type Role, type RoleInput } from '@/shared'
import { useMemo, useState } from 'react'
import { toast } from 'sonner'
import { ProblemAlert } from '@/components/app/ProblemAlert'
import { Spinner } from '@/components/app/Spinner'
import { LField, TextInput } from '@/components/fields'
import { useEmptyL } from '@/components/useEmptyL'
import { Button } from '@/components/ui/button'
import { Checkbox } from '@/components/ui/checkbox'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { Label } from '@/components/ui/label'

/** Create/edit a role: code (immutable once created), name/description per language, permissions grouped by `group`. */
export function RoleEditor({ role, permissions, onClose, onSaved }: { role?: Role; permissions: Permission[]; onClose: () => void; onSaved: () => void }) {
  const { t, l, formatNumber } = useLocale()
  const emptyL = useEmptyL()
  const [value, setValue] = useState<RoleInput>(() => (role ? { code: role.code, name: role.name, description: role.description, permissions: role.permissions } : { code: '', name: emptyL(), description: emptyL(), permissions: [] }))
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<unknown>()
  const [submitted, setSubmitted] = useState(false)
  const groups = useMemo(() => {
    const map = new Map<string, Permission[]>()
    for (const p of permissions) map.set(p.group, [...(map.get(p.group) ?? []), p])
    return [...map.entries()]
  }, [permissions])

  const toggle = (codes: string[], on: boolean) => setValue((v) => ({ ...v, permissions: on ? [...new Set([...v.permissions, ...codes])] : v.permissions.filter((c) => !codes.includes(c)) }))

  const save = async () => {
    setSubmitted(true)
    setBusy(true)
    setError(undefined)
    try {
      if (role) await accessApi.updateRole(role.id, value)
      else await accessApi.createRole(value)
      toast.success(t('toast.saved'))
      onSaved()
    } catch (err) {
      setError(err)
    } finally {
      setBusy(false)
    }
  }

  const title = role ? t('access.editRole') : t('access.newRole')
  return (
    <Dialog open onOpenChange={(o) => !o && !busy && onClose()}>
      <DialogContent className="flex max-h-(--dialog-max-h) flex-col gap-0 p-0 sm:max-w-3xl">
        <form noValidate
          className="flex min-h-0 flex-col"
          onSubmit={(e) => {
            e.preventDefault()
            void save()
          }}
        >
          <DialogHeader className="border-b p-6">
            <DialogTitle>{title}</DialogTitle>
            <DialogDescription>{t('access.cacheNote')}</DialogDescription>
          </DialogHeader>
          <div className="min-h-0 flex-1 overflow-y-auto">
            <div className="flex flex-col gap-5 p-6">
              <ProblemAlert error={error} className="my-0" />
              <TextInput id="role-code" label={t('access.code')} isRequired isReadonly={!!role} dir="ltr" value={value.code} onChange={(code) => setValue({ ...value, code })} />
              <LField id="role-name" label={t('catalog.name')} isRequired showErrors={submitted} value={value.name} onChange={(name) => setValue({ ...value, name })} />
              <LField id="role-desc" label={t('editor.description')} value={value.description} onChange={(description) => setValue({ ...value, description })} />
              <fieldset className="flex flex-col gap-4">
                <legend className="mb-2 text-sm font-semibold">
                  {t('access.permissions')} <span className="font-normal text-muted-foreground">({formatNumber(value.permissions.length)})</span>
                </legend>
                <div className="grid gap-4 md:grid-cols-2">
                  {groups.map(([group, perms]) => {
                    const codes = perms.map((p) => p.code)
                    const selected = codes.filter((c) => value.permissions.includes(c)).length
                    const all = selected === codes.length
                    return (
                      <div key={group} className="rounded-lg border p-3">
                        <div className="mb-2 flex items-center gap-2 border-b pb-2">
                          <Checkbox id={`grp-${group}`} checked={all ? true : selected > 0 ? 'indeterminate' : false} onCheckedChange={(v) => toggle(codes, v === true)} />
                          <Label htmlFor={`grp-${group}`} className="flex-1 font-semibold">
                            <bdi>{group}</bdi>
                          </Label>
                          <span className="text-xs text-muted-foreground tabular-nums">
                            {formatNumber(selected)}/{formatNumber(codes.length)}
                          </span>
                        </div>
                        <ul className="flex flex-col gap-2">
                          {perms.map((p) => (
                            <li key={p.code} className="flex items-start gap-2">
                              <Checkbox id={`perm-${p.code}`} className="mt-0.5" checked={value.permissions.includes(p.code)} onCheckedChange={(v) => toggle([p.code], v === true)} />
                              <Label htmlFor={`perm-${p.code}`} className="flex flex-col items-start gap-0.5 font-normal">
                                <span>{l(p.name) || p.code}</span>
                                <span className="font-mono text-xs text-muted-foreground" dir="ltr">
                                  {p.code}
                                </span>
                              </Label>
                            </li>
                          ))}
                        </ul>
                      </div>
                    )
                  })}
                </div>
              </fieldset>
            </div>
          </div>
          <DialogFooter className="border-t p-4">
            <Button type="button" variant="outline" disabled={busy} onClick={onClose}>
              {t('common.cancel')}
            </Button>
            <Button type="submit" disabled={busy}>
              {busy && <Spinner />}
              {t('common.save')}
            </Button>
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  )
}
