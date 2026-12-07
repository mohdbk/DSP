import { accessApi, fetchList, useLocale, useServerList, type Assignment, type ListQuery, type PrincipalType, type Role } from '@/shared'
import { TrashIcon, UserIcon, UserPlusIcon, UsersThreeIcon } from '@phosphor-icons/react'
import { useCallback, useState } from 'react'
import { toast } from 'sonner'
import { ConfirmDialog } from '@/components/app/ConfirmDialog'
import { DataTable } from '@/components/app/DataTable'
import { problemText } from '@/components/app/problem'
import { ProblemAlert } from '@/components/app/ProblemAlert'
import { Spinner } from '@/components/app/Spinner'
import { StaffPicker } from '@/components/app/StaffPicker'
import { RadioChoice, TextInput } from '@/components/fields'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'

/** Users and AD groups assigned to a role; add (User | Group) or remove. */
export function Assignments({ role, canManage, onChanged }: { role: Role; canManage: boolean; onChanged: () => void }) {
  const { t, l, formatDateTime } = useLocale()
  // Assignments of this role: a server-side list (prefix "a." keeps its search and paging apart in the URL).
  const fetcher = useCallback((query: ListQuery, signal: AbortSignal) => fetchList<Assignment>('/access/assignments', { ...query, filters: { ...query.filters, roleId: [role.id] } }, signal), [role.id])
  const list = useServerList<Assignment>(fetcher, { prefix: 'a.', key: role.id, defaults: { sort: ['principalName'], pageSize: 10, facets: ['principalType'] } })
  const reload = list.reload
  const [type, setType] = useState<PrincipalType>('Group')
  const [principalId, setPrincipalId] = useState('')
  const [principalName, setPrincipalName] = useState('')
  const [busy, setBusy] = useState<string>()
  const [addError, setAddError] = useState<unknown>()
  const [removing, setRemoving] = useState<Assignment>()

  const add = async () => {
    if (!principalId.trim()) return
    setBusy('add')
    setAddError(undefined)
    try {
      const name = principalName.trim() || principalId.trim()
      await accessApi.assign({ roleId: role.id, principalType: type, principalId: principalId.trim(), principalName: name })
      toast.success(t('toast.assigned', { name, role: l(role.name) }))
      setPrincipalId('')
      setPrincipalName('')
      reload()
      onChanged()
    } catch (err) {
      setAddError(err)
    } finally {
      setBusy(undefined)
    }
  }

  const remove = async () => {
    if (!removing) return
    setBusy(removing.id)
    try {
      await accessApi.unassign(removing.id)
      toast.success(t('toast.unassigned', { name: removing.principalName, role: l(role.name) }))
      reload()
      onChanged()
    } catch (err) {
      toast.error(problemText(err, t('common.errorTitle')))
    } finally {
      setBusy(undefined)
      setRemoving(undefined)
    }
  }

  return (
    <Card>
      <CardHeader>
        <CardTitle>
          <h3>{t('access.assignments')}</h3>
        </CardTitle>
        <CardDescription>{t('access.cacheNote')}</CardDescription>
      </CardHeader>
      <CardContent className="flex flex-col gap-6">
        <DataTable
          id="role-assignments"
          list={list}
          caption={t('access.assignments')}
          columns={[
            {
              id: 'principalName',
              header: t('access.principalName'),
              sortable: true,
              cell: (a: Assignment) => (
                <span className="flex items-center gap-2">
                  {a.principalType === 'Group' ? <UsersThreeIcon className="size-4 shrink-0 text-muted-foreground" aria-hidden="true" /> : <UserIcon className="size-4 shrink-0 text-muted-foreground" aria-hidden="true" />}
                  <span className="min-w-0">
                    <span className="block font-medium">{a.principalName}</span>
                    <span className="block truncate font-mono text-xs text-muted-foreground" dir="ltr">
                      {a.principalId}
                    </span>
                  </span>
                </span>
              ),
            },
            { id: 'principalType', header: t('access.principalType'), cell: (a: Assignment) => <Badge variant={a.principalType === 'Group' ? 'purple' : 'techblue'}>{a.principalType === 'Group' ? t('access.group') : t('access.user')}</Badge> },
            { id: 'createdAt', header: t('access2.assigned'), sortable: true, hideBelow: 'lg', cell: (a: Assignment) => <span className="text-xs text-muted-foreground">{t('access.assignedBy', { by: a.createdBy, at: formatDateTime(a.createdAt) })}</span> },
          ]}
          rowKey={(a) => a.id}
          filters={[
            {
              field: 'principalType',
              label: t('access.principalType'),
              kind: 'select',
              facet: true,
              options: [
                { value: 'Group', label: t('access.group') },
                { value: 'User', label: t('access.user') },
              ],
            },
          ]}
          rowActions={canManage ? (a) => [{ label: t('access.remove'), icon: TrashIcon, destructive: true, disabled: busy === a.id, onSelect: () => setRemoving(a) }] : undefined}
          empty={{ icon: UsersThreeIcon, title: t('access.noAssignments') }}
        />
        {canManage && (
          <form noValidate
            className="flex flex-col gap-4 rounded-lg border border-dashed bg-muted/40 p-4"
            onSubmit={(e) => {
              e.preventDefault()
              void add()
            }}
          >
            <p className="text-sm font-semibold">{t('access.addAssignment')}</p>
            <ProblemAlert error={addError} className="my-0" />
            <RadioChoice
              id="principal-type"
              label={t('access.principalType')}
              value={type}
              onChange={(next) => {
                setType(next)
                setPrincipalId('')
                setPrincipalName('')
              }}
              options={[
                { value: 'Group' as const, label: t('access.group') },
                { value: 'User' as const, label: t('access.user') },
              ]}
            />
            {type === 'User' ? (
              // Users come from the staff directory (people who signed in, or were added under Staff directory).
              <StaffPicker
                id="principal-user"
                label={t('access.user')}
                hint={t('staff.pickerHint')}
                isRequired
                className="md:max-w-md"
                value={principalId || null}
                onChange={(userId, member) => {
                  setPrincipalId(userId ?? '')
                  setPrincipalName(member ? l(member.name) : '')
                }}
              />
            ) : (
              <div className="grid gap-4 md:grid-cols-2">
                <TextInput id="principal-id" label={t('access.principalId')} hint={t('access2.principalHint')} isRequired dir="ltr" value={principalId} onChange={setPrincipalId} />
                <TextInput id="principal-name" label={t('access.principalName')} value={principalName} onChange={setPrincipalName} />
              </div>
            )}
            <div>
              <Button type="submit" disabled={busy === 'add' || !principalId.trim()}>
                {busy === 'add' ? <Spinner /> : <UserPlusIcon aria-hidden="true" />}
                {t('access.addAssignment')}
              </Button>
            </div>
          </form>
        )}
      </CardContent>
      <ConfirmDialog
        open={!!removing}
        onOpenChange={(o) => !o && setRemoving(undefined)}
        title={t('access.remove')}
        description={t('access.unassignConfirm', { name: removing?.principalName ?? '', role: l(role.name) })}
        confirmLabel={t('access.remove')}
        destructive
        busy={!!removing && busy === removing.id}
        onConfirm={() => void remove()}
      />
    </Card>
  )
}
