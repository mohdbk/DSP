import { accessApi, useAsync, useLocale, type Role } from '@/shared'
import { LockKeyIcon, PencilSimpleIcon, PlusIcon, ShieldCheckIcon, TrashIcon } from '@phosphor-icons/react'
import { useMemo, useState } from 'react'
import { useSearchParams } from 'react-router'
import { toast } from 'sonner'
import { P } from '@/access/permissions'
import { useAccess } from '@/access/useAccess'
import { ConfirmDialog } from '@/components/app/ConfirmDialog'
import { CardsSkeleton, EmptyState, Page, PageHeader } from '@/components/app/Page'
import { problemText } from '@/components/app/problem'
import { ProblemAlert } from '@/components/app/ProblemAlert'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Card, CardAction, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { cn } from '@/lib/utils'
import { Assignments } from './Assignments'
import { RoleEditor } from './RoleEditor'

export default function AccessAdmin() {
  const { t, l, formatNumber } = useLocale()
  const { has } = useAccess()
  const [params, setParams] = useSearchParams()
  const roles = useAsync((signal) => accessApi.roles(signal), 'roles')
  const permissions = useAsync((signal) => accessApi.permissions(signal), 'permissions')
  const [editor, setEditor] = useState<{ role?: Role }>()
  const [deleting, setDeleting] = useState<Role>()
  const [busy, setBusy] = useState(false)
  const canRoles = has(P.accessRolesManage)
  const selected = roles.data?.find((r) => r.id === params.get('role')) ?? roles.data?.[0]

  // permissions of the selected role grouped by permission group
  const grouped = useMemo(() => {
    const map = new Map<string, string[]>()
    for (const code of selected?.permissions ?? []) {
      const group = permissions.data?.find((p) => p.code === code)?.group ?? code.split('.')[0]
      map.set(group, [...(map.get(group) ?? []), code])
    }
    return [...map.entries()]
  }, [selected, permissions.data])

  const remove = async () => {
    if (!deleting) return
    setBusy(true)
    try {
      await accessApi.deleteRole(deleting.id)
      toast.success(t('toast.deleted', { name: l(deleting.name) }))
      setParams({})
      roles.reload()
    } catch (err) {
      toast.error(problemText(err, t('common.errorTitle')))
    } finally {
      setDeleting(undefined)
      setBusy(false)
    }
  }

  return (
    <Page>
      <PageHeader
        title={t('nav.access')}
        description={t('access2.lead')}
        actions={
          canRoles && (
            <Button onClick={() => setEditor({})}>
              <PlusIcon aria-hidden="true" />
              {t('access.newRole')}
            </Button>
          )
        }
      />
      <ProblemAlert error={roles.error ?? permissions.error} />
      {roles.loading && !roles.data && <CardsSkeleton count={2} className="lg:grid-cols-3" />}
      {roles.data && (
        <div className="grid items-start gap-6 lg:grid-cols-3">
          <Card className="gap-2 py-3">
            <CardHeader className="px-4">
              <CardTitle>
                <h2 className="text-sm font-semibold text-muted-foreground">{t('access.roles')}</h2>
              </CardTitle>
            </CardHeader>
            <CardContent className="px-2">
              <ul className="flex flex-col gap-1" role="list">
                {roles.data.map((r) => {
                  const active = selected?.id === r.id
                  return (
                    <li key={r.id}>
                      <Button variant="ghost" aria-current={active ? 'true' : undefined} className={cn('h-auto w-full justify-start px-3 py-2 text-start', active && 'bg-brand-soft text-foreground ring-1 ring-primary/30 hover:bg-brand-soft')} onClick={() => setParams({ role: r.id })}>
                        <ShieldCheckIcon weight={active ? 'fill' : 'regular'} className="shrink-0" aria-hidden="true" />
                        <span className="flex min-w-0 flex-1 flex-col items-start">
                          <span className="truncate font-medium">{l(r.name)}</span>
                          <span className="text-xs font-normal text-muted-foreground">
                            <span dir="ltr">{r.code}</span> · {t('access.assignmentCount', { count: r.assignmentCount, n: formatNumber(r.assignmentCount) })}
                          </span>
                        </span>
                        {r.isSystem && <LockKeyIcon className="shrink-0 text-muted-foreground" aria-label={t('access.system')} />}
                      </Button>
                    </li>
                  )
                })}
              </ul>
            </CardContent>
          </Card>
          {selected ? (
            <div className="flex min-w-0 flex-col gap-6 lg:col-span-2">
              <Card>
                <CardHeader>
                  <CardTitle className="flex flex-wrap items-center gap-2">
                    <h2 className="text-lg">{l(selected.name)}</h2>
                    {selected.isSystem && <Badge variant="slate">{t('access.system')}</Badge>}
                  </CardTitle>
                  <CardDescription>
                    <span dir="ltr" className="font-mono text-xs">
                      {selected.code}
                    </span>
                    {selected.description && l(selected.description) && <span className="mt-1 block">{l(selected.description)}</span>}
                  </CardDescription>
                  {canRoles && (
                    <CardAction className="flex gap-1">
                      <Button size="sm" variant="outline" onClick={() => setEditor({ role: selected })}>
                        <PencilSimpleIcon aria-hidden="true" />
                        {t('common.edit')}
                      </Button>
                      {!selected.isSystem && (
                        <Button size="sm" variant="ghost" className="text-destructive hover:bg-destructive/10 hover:text-destructive" onClick={() => setDeleting(selected)}>
                          <TrashIcon aria-hidden="true" />
                          {t('access.deleteRole')}
                        </Button>
                      )}
                    </CardAction>
                  )}
                </CardHeader>
                <CardContent className="flex flex-col gap-4">
                  <h3 className="text-sm font-semibold">
                    {t('access.permissions')} <span className="font-normal text-muted-foreground">({formatNumber(selected.permissions.length)})</span>
                  </h3>
                  {grouped.length === 0 && <p className="text-sm text-muted-foreground">{t('access.noPermissions')}</p>}
                  {grouped.map(([group, codes]) => (
                    <div key={group} className="space-y-2">
                      <p className="text-xs font-medium tracking-wide text-muted-foreground uppercase">
                        <bdi>{group}</bdi>
                      </p>
                      <ul className="flex flex-wrap gap-1.5">
                        {codes.map((code) => (
                          <li key={code}>
                            <Badge variant="gold" title={code}>
                              {l(permissions.data?.find((p) => p.code === code)?.name) || code}
                            </Badge>
                          </li>
                        ))}
                      </ul>
                    </div>
                  ))}
                </CardContent>
              </Card>
              <Assignments key={selected.id} role={selected} canManage={has(P.accessAssignmentsManage)} onChanged={roles.reload} />
            </div>
          ) : (
            <EmptyState icon={ShieldCheckIcon} title={t('access.selectRole')} className="lg:col-span-2" />
          )}
        </div>
      )}
      {editor && (
        <RoleEditor
          key={editor.role?.id ?? 'new'}
          role={editor.role}
          permissions={permissions.data ?? []}
          onClose={() => setEditor(undefined)}
          onSaved={() => {
            setEditor(undefined)
            roles.reload()
          }}
        />
      )}
      <ConfirmDialog
        open={!!deleting}
        onOpenChange={(o) => !o && setDeleting(undefined)}
        title={t('access.deleteRole')}
        description={t('access.deleteConfirm', { name: deleting ? l(deleting.name) : '' })}
        confirmLabel={t('access.deleteRole')}
        destructive
        busy={busy}
        onConfirm={() => void remove()}
      />
    </Page>
  )
}
