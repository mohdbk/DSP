import { accessApi, useLocale, useServerList, type L, type ListQuery, type StaffMember } from '@/shared'
import { EyeIcon, EyeSlashIcon, IdentificationCardIcon, PencilSimpleIcon, UserPlusIcon } from '@phosphor-icons/react'
import { useCallback, useState } from 'react'
import { toast } from 'sonner'
import { P } from '@/access/permissions'
import { useAccess } from '@/access/useAccess'
import { DataTable, NameCell, type DataColumn, type FilterDef, type RowAction } from '@/components/app/DataTable'
import { Page, PageHeader } from '@/components/app/Page'
import { problemText } from '@/components/app/problem'
import { ProblemAlert } from '@/components/app/ProblemAlert'
import { Spinner } from '@/components/app/Spinner'
import { ToneBadge } from '@/components/app/StatusBadges'
import { LField, TextInput } from '@/components/fields'
import { useEmptyL } from '@/components/useEmptyL'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'

interface Draft {
  member?: StaffMember
  userId: string
  name: L
  email: string
}

/**
 * The staff directory: everyone who can be picked when assigning tasks, team leaders and roles. People are recorded
 * when they first sign in to the back office; an administrator can add someone ahead of time, correct a name, or hide a
 * person from the pickers (their name stays in history).
 */
export default function StaffDirectory() {
  const { t, l, formatDateTime, formatNumber } = useLocale()
  const { has } = useAccess()
  const canManage = has(P.accessAssignmentsManage)
  const emptyL = useEmptyL()
  const fetcher = useCallback((query: ListQuery, signal: AbortSignal) => accessApi.staff(query, signal), [])
  const list = useServerList<StaffMember>(fetcher, { defaults: { sort: ['name'], filters: { isActive: ['true'] }, facets: ['source'] } })
  const [draft, setDraft] = useState<Draft>()
  const [submitted, setSubmitted] = useState(false)
  const [busy, setBusy] = useState<string>()
  const [saveError, setSaveError] = useState<unknown>()

  const open = (member?: StaffMember) => {
    setSubmitted(false)
    setSaveError(undefined)
    setDraft(member ? { member, userId: member.userId, name: { ...emptyL(), ...member.name }, email: member.email ?? '' } : { userId: '', name: emptyL(), email: '' })
  }

  const save = async () => {
    if (!draft) return
    setSubmitted(true)
    if (!draft.userId.trim() || !Object.values(draft.name).some((v) => v.trim())) return
    setBusy('save')
    setSaveError(undefined)
    try {
      const body = { userId: draft.userId.trim(), name: draft.name, email: draft.email.trim() || null }
      const saved = draft.member ? await accessApi.updateStaff(draft.member.id, body) : await accessApi.addStaff(body)
      toast.success(t(draft.member ? 'staff.savedToast' : 'staff.addedToast', { name: l(saved.name) }))
      setDraft(undefined)
      list.reload()
    } catch (err) {
      setSaveError(err)
    } finally {
      setBusy(undefined)
    }
  }

  const setActive = async (member: StaffMember, isActive: boolean) => {
    setBusy(member.id)
    try {
      await accessApi.setStaffActive(member.id, isActive)
      toast.success(t(isActive ? 'staff.shownToast' : 'staff.hiddenToast', { name: l(member.name) }))
      list.reload()
    } catch (err) {
      toast.error(problemText(err, t('common.errorTitle')))
    } finally {
      setBusy(undefined)
    }
  }

  const filters: FilterDef[] = [
    { field: 'isActive', label: t('staff.shownInPickers'), kind: 'boolean' },
    {
      field: 'source',
      label: t('staff.source'),
      kind: 'select',
      facet: true,
      options: [
        { value: 'SignIn', label: t('staff.sourceSignIn') },
        { value: 'Added', label: t('staff.sourceAdded') },
      ],
    },
  ]
  const columns: DataColumn<StaffMember>[] = [
    {
      id: 'name',
      header: t('staff.name'),
      sortable: true,
      cell: (s) => <NameCell name={<span dir="auto">{l(s.name) || s.userId}</span>} secondary={s.email ? <span dir="ltr">{s.email}</span> : undefined} />,
    },
    { id: 'userId', header: t('staff.userId'), sortable: true, hideBelow: 'md', cell: (s) => <span dir="ltr" className="font-mono text-xs">{s.userId}</span> },
    {
      id: 'groups',
      header: t('staff.groups'),
      hideBelow: 'xl',
      className: 'whitespace-normal',
      cell: (s) =>
        s.groups.length === 0 ? (
          <span className="text-muted-foreground">{t('common.noValue')}</span>
        ) : (
          <span className="text-xs text-muted-foreground" title={s.groups.join(', ')} dir="ltr">
            {s.groups.slice(0, 3).join(', ')}
            {s.groups.length > 3 && ` +${formatNumber(s.groups.length - 3)}`}
          </span>
        ),
    },
    {
      id: 'status',
      header: t('staff.status'),
      cell: (s) =>
        s.isActive ? <ToneBadge tone="green" icon={EyeIcon} label={t('staff.shown')} /> : <ToneBadge tone="slate" icon={EyeSlashIcon} label={t('staff.hidden')} />,
    },
    {
      id: 'lastSeenAt',
      header: t('staff.lastSeen'),
      sortable: true,
      hideBelow: 'lg',
      cell: (s) => <span className="text-xs text-muted-foreground">{s.lastSeenAt ? formatDateTime(s.lastSeenAt) : t('staff.neverSignedIn')}</span>,
    },
  ]
  const rowActions = canManage
    ? (s: StaffMember): RowAction[] => [
        { label: t('staff.edit'), icon: PencilSimpleIcon, onSelect: () => open(s) },
        s.isActive
          ? { label: t('staff.hide'), icon: EyeSlashIcon, disabled: busy === s.id, onSelect: () => void setActive(s, false), separatorBefore: true }
          : { label: t('staff.show'), icon: EyeIcon, disabled: busy === s.id, onSelect: () => void setActive(s, true), separatorBefore: true },
      ]
    : undefined

  const nameMissing = submitted && draft && !Object.values(draft.name).some((v) => v.trim())

  return (
    <Page>
      <PageHeader
        title={t('staff.title')}
        description={t('staff.lead')}
        actions={
          canManage && (
            <Button onClick={() => open()}>
              <UserPlusIcon aria-hidden="true" />
              {t('staff.add')}
            </Button>
          )
        }
      />
      <DataTable
        id="staff"
        list={list}
        caption={t('staff.title')}
        columns={columns}
        rowKey={(s) => s.id}
        filters={filters}
        rowActions={rowActions}
        empty={{ icon: IdentificationCardIcon, title: t('staff.empty') }}
      />

      <Dialog open={!!draft} onOpenChange={(o) => !o && !busy && setDraft(undefined)}>
        <DialogContent>
          <form noValidate
            className="flex flex-col gap-4"
            onSubmit={(e) => {
              e.preventDefault()
              void save()
            }}
          >
            <DialogHeader>
              <DialogTitle>{draft?.member ? t('staff.editTitle', { name: l(draft.member.name) }) : t('staff.add')}</DialogTitle>
              <DialogDescription>{draft?.member ? t('staff.editLead') : t('staff.addLead')}</DialogDescription>
            </DialogHeader>
            {draft && (
              <>
                <ProblemAlert error={saveError} className="my-0" />
                <TextInput
                  id="staff-user-id"
                  label={t('staff.userId')}
                  hint={t('staff.userIdHint')}
                  isRequired
                  isReadonly={!!draft.member}
                  dir="ltr"
                  value={draft.userId}
                  error={submitted && !draft.userId.trim() ? t('staff.userIdRequired') : undefined}
                  onChange={(userId) => setDraft({ ...draft, userId })}
                />
                <LField id="staff-name" label={t('staff.name')} isRequired showErrors={!!nameMissing} value={draft.name} onChange={(name) => setDraft({ ...draft, name })} />
                <TextInput id="staff-email" label={t('staff.email')} type="email" dir="ltr" value={draft.email} onChange={(email) => setDraft({ ...draft, email })} />
                {draft.member?.source === 'SignIn' && <p className="text-sm text-muted-foreground">{t('staff.signInOverwrites')}</p>}
              </>
            )}
            <DialogFooter>
              <Button type="button" variant="outline" onClick={() => setDraft(undefined)} disabled={!!busy}>
                {t('common.cancel')}
              </Button>
              <Button type="submit" disabled={!!busy}>
                {busy === 'save' && <Spinner />}
                {t('common.save')}
              </Button>
            </DialogFooter>
          </form>
        </DialogContent>
      </Dialog>
    </Page>
  )
}
