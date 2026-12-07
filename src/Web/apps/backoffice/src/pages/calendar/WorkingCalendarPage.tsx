import { useAsync, useLocale, type L } from '@/shared'
import { CalendarDotsIcon, ClockIcon, FloppyDiskIcon, PlusIcon, TrashIcon } from '@phosphor-icons/react'
import { useState } from 'react'
import { toast } from 'sonner'
import { P } from '@/access/permissions'
import { useAccess } from '@/access/useAccess'
import { ConfirmDialog } from '@/components/app/ConfirmDialog'
import { EmptyState, Page, PageHeader, TableCard, TableSkeleton } from '@/components/app/Page'
import { ProblemAlert } from '@/components/app/ProblemAlert'
import { Spinner } from '@/components/app/Spinner'
import { CheckboxInput, LField, TextInput } from '@/components/fields'
import { useEmptyL } from '@/components/useEmptyL'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { Table, TableBody, TableCaption, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { calendarApi, fromTimeInput, toTimeInput, WEEK, type DayOfWeek, type Holiday, type SpecialHours, type WorkingCalendar } from './api'

/** One row of the weekly table: closed days keep their last hours so re-opening restores them. */
interface DayRow {
  day: DayOfWeek
  open: boolean
  start: string
  end: string
}

interface Settings {
  timeZoneId: string
  days: DayRow[]
}

const settingsOf = (c: WorkingCalendar): Settings => ({
  timeZoneId: c.timeZoneId,
  days: WEEK.map((day) => {
    const hours = c.weeklyHours.find((h) => h.day === day)
    return hours ? { day, open: true, start: toTimeInput(hours.start), end: toTimeInput(hours.end) } : { day, open: false, start: '07:30', end: '15:30' }
  }),
})

const periodDays = (p: { from: string; to: string }) => Math.round((Date.parse(p.to) - Date.parse(p.from)) / 86_400_000) + 1

/**
 * The working calendar used by SLAs and timers in working hours or days: opening hours per weekday, special periods with
 * different hours (e.g. Ramadan), public holidays (single days or ranges such as Eid) and the time zone. Stored in the
 * database; changes apply to timers set from now on.
 */
export default function WorkingCalendarPage() {
  const { t, l, formatDate, formatDateTime, formatNumber } = useLocale()
  const { has } = useAccess()
  const emptyL = useEmptyL()
  const canEdit = has(P.workflowsCalendarManage)
  const { data, error, loading, reload } = useAsync((signal) => calendarApi.get(signal), 'working-calendar')
  // The latest calendar (from a save) or the loaded one; edits are a draft over it until saved.
  const [saved, setSaved] = useState<WorkingCalendar>()
  const calendar = saved ?? data
  const [draft, setSettings] = useState<Settings>()
  const settings = draft ?? (calendar ? settingsOf(calendar) : undefined)
  const [busy, setBusy] = useState(false)
  const [saveError, setSaveError] = useState<unknown>()
  const [adding, setAdding] = useState<{ from: string; to: string; name: L }>()
  const [addError, setAddError] = useState<unknown>()
  const [removing, setRemoving] = useState<Holiday>()
  const [addingSpecial, setAddingSpecial] = useState<{ from: string; to: string; start: string; end: string; name: L }>()
  const [removingSpecial, setRemovingSpecial] = useState<SpecialHours>()

  const apply = (updated: WorkingCalendar) => {
    setSaved(updated)
    setSettings(undefined)
  }

  const save = async () => {
    if (!settings) return
    setBusy(true)
    setSaveError(undefined)
    try {
      apply(
        await calendarApi.update({
          timeZoneId: settings.timeZoneId,
          weeklyHours: settings.days.filter((d) => d.open).map((d) => ({ day: d.day, start: fromTimeInput(d.start), end: fromTimeInput(d.end) })),
        }),
      )
      toast.success(t('calendar.saved'))
    } catch (e) {
      setSaveError(e)
    } finally {
      setBusy(false)
    }
  }

  const addHoliday = async () => {
    if (!adding) return
    setBusy(true)
    setAddError(undefined)
    try {
      apply(await calendarApi.addHoliday({ from: adding.from, to: adding.to || null, name: adding.name }))
      setAdding(undefined)
      toast.success(t('calendar.holidayAdded'))
    } catch (e) {
      setAddError(e)
    } finally {
      setBusy(false)
    }
  }

  const removeHoliday = async () => {
    if (!removing) return
    setBusy(true)
    try {
      apply(await calendarApi.removeHoliday(removing.id))
      toast.success(t('calendar.holidayRemoved'))
      setRemoving(undefined)
    } catch (e) {
      setSaveError(e)
      setRemoving(undefined)
    } finally {
      setBusy(false)
    }
  }

  const addSpecial = async () => {
    if (!addingSpecial) return
    setBusy(true)
    setAddError(undefined)
    try {
      apply(
        await calendarApi.addSpecialHours({
          from: addingSpecial.from,
          to: addingSpecial.to || null,
          start: fromTimeInput(addingSpecial.start),
          end: fromTimeInput(addingSpecial.end),
          name: addingSpecial.name,
        }),
      )
      setAddingSpecial(undefined)
      toast.success(t('calendar.specialAdded'))
    } catch (e) {
      setAddError(e)
    } finally {
      setBusy(false)
    }
  }

  const removeSpecial = async () => {
    if (!removingSpecial) return
    setBusy(true)
    try {
      apply(await calendarApi.removeSpecialHours(removingSpecial.id))
      toast.success(t('calendar.specialRemoved'))
      setRemovingSpecial(undefined)
    } catch (e) {
      setSaveError(e)
      setRemovingSpecial(undefined)
    } finally {
      setBusy(false)
    }
  }

  const setDay = (day: DayOfWeek, change: Partial<DayRow>) =>
    settings && setSettings({ ...settings, days: settings.days.map((d) => (d.day === day ? { ...d, ...change } : d)) })
  const dirty = !!calendar && !!draft && JSON.stringify(settingsOf(calendar)) !== JSON.stringify(draft)
  const invalidDay = settings?.days.some((d) => d.open && (!d.start || !d.end || d.end <= d.start)) ?? false
  const noOpenDay = settings ? !settings.days.some((d) => d.open) : false

  return (
    <Page>
      <PageHeader
        title={t('calendar.title')}
        description={t('calendar.lead')}
        meta={calendar && <span className="text-xs text-muted-foreground">{t('calendar.updated', { at: formatDateTime(calendar.updatedAt), by: calendar.updatedBy })}</span>}
      />
      <ProblemAlert error={error} actions={<Button size="sm" variant="outline" onClick={reload}>{t('common.retry')}</Button>} />
      {loading && !data && <TableSkeleton columns={3} />}

      {settings && calendar && (
        <div className="flex flex-col gap-6">
          <Card>
            <CardHeader>
              <CardTitle>{t('calendar.weeklyHoursTitle')}</CardTitle>
              <CardDescription>{t('calendar.weeklyHoursLead')}</CardDescription>
            </CardHeader>
            <CardContent className="flex flex-col gap-5">
              <ProblemAlert error={saveError} />
              <Table>
                <TableCaption className="sr-only">{t('calendar.weeklyHoursTitle')}</TableCaption>
                <TableHeader>
                  <TableRow className="hover:bg-transparent">
                    <TableHead>{t('calendar.weekday')}</TableHead>
                    <TableHead>{t('calendar.openDay')}</TableHead>
                    <TableHead>{t('calendar.dayStart')}</TableHead>
                    <TableHead>{t('calendar.dayEnd')}</TableHead>
                  </TableRow>
                </TableHeader>
                <TableBody>
                  {settings.days.map((d) => {
                    const bad = d.open && (!d.start || !d.end || d.end <= d.start)
                    return (
                      <TableRow key={d.day}>
                        <TableCell className="font-medium">{t(`calendar.day.${d.day}`)}</TableCell>
                        <TableCell>
                          <CheckboxInput
                            id={`open-${d.day}`}
                            label={d.open ? t('calendar.dayOpen') : t('calendar.dayClosed')}
                            checked={d.open}
                            isDisabled={!canEdit}
                            onChange={(open) => setDay(d.day, { open })}
                          />
                        </TableCell>
                        <TableCell>
                          {d.open && (
                            <TextInput
                              id={`start-${d.day}`}
                              label={t('calendar.dayStart')}
                              className="[&_label]:sr-only"
                              type="time"
                              dir="ltr"
                              value={d.start}
                              isReadonly={!canEdit}
                              onChange={(start) => setDay(d.day, { start })}
                            />
                          )}
                        </TableCell>
                        <TableCell>
                          {d.open && (
                            <TextInput
                              id={`end-${d.day}`}
                              label={t('calendar.dayEnd')}
                              className="[&_label]:sr-only"
                              type="time"
                              dir="ltr"
                              value={d.end}
                              isReadonly={!canEdit}
                              error={bad ? t('calendar.dayEndAfterStart') : undefined}
                              onChange={(end) => setDay(d.day, { end })}
                            />
                          )}
                        </TableCell>
                      </TableRow>
                    )
                  })}
                </TableBody>
              </Table>
              {noOpenDay && <p className="text-sm text-destructive">{t('calendar.atLeastOneDay')}</p>}
              <div className="grid gap-4 sm:grid-cols-3">
                <TextInput id="time-zone" label={t('calendar.timeZone')} hint={t('calendar.timeZoneHint')} dir="ltr" value={settings.timeZoneId} isReadonly={!canEdit} onChange={(timeZoneId) => setSettings({ ...settings, timeZoneId: timeZoneId.trim() })} />
              </div>
              {canEdit && (
                <div className="flex justify-end">
                  <Button disabled={!dirty || busy || invalidDay || noOpenDay} onClick={() => void save()}>
                    {busy ? <Spinner /> : <FloppyDiskIcon aria-hidden="true" />}
                    {t('calendar.save')}
                  </Button>
                </div>
              )}
            </CardContent>
          </Card>

          <div className="flex flex-col gap-3">
            <div className="flex flex-wrap items-center justify-between gap-3">
              <div>
                <h2 className="text-lg font-semibold">{t('calendar.holidaysTitle')}</h2>
                <p className="text-sm text-muted-foreground">{t('calendar.holidaysLead')}</p>
              </div>
              {canEdit && (
                <Button
                  onClick={() => {
                    setAddError(undefined)
                    setAdding({ from: '', to: '', name: emptyL() })
                  }}
                >
                  <PlusIcon aria-hidden="true" />
                  {t('calendar.addHoliday')}
                </Button>
              )}
            </div>
            {calendar.holidays.length === 0 ? (
              <EmptyState icon={CalendarDotsIcon} title={t('calendar.noHolidays')} />
            ) : (
              <TableCard>
                <Table>
                  <TableCaption className="sr-only">{t('calendar.holidaysTitle')}</TableCaption>
                  <TableHeader>
                    <TableRow className="hover:bg-transparent">
                      <TableHead>{t('calendar.holidayName')}</TableHead>
                      <TableHead>{t('calendar.holidayDates')}</TableHead>
                      <TableHead>{t('calendar.holidayDays')}</TableHead>
                      {canEdit && <TableHead className="text-end">{t('tasks.actions')}</TableHead>}
                    </TableRow>
                  </TableHeader>
                  <TableBody>
                    {calendar.holidays.map((h) => (
                      <TableRow key={h.id}>
                        <TableCell className="font-medium" dir="auto">
                          {l(h.name)}
                        </TableCell>
                        <TableCell className="tabular-nums">{h.from === h.to ? formatDate(h.from) : t('calendar.range', { from: formatDate(h.from), to: formatDate(h.to) })}</TableCell>
                        <TableCell className="tabular-nums">{formatNumber(periodDays(h))}</TableCell>
                        {canEdit && (
                          <TableCell className="text-end">
                            <Button size="sm" variant="ghost" className="text-destructive hover:text-destructive" onClick={() => setRemoving(h)}>
                              <TrashIcon aria-hidden="true" />
                              {t('calendar.remove')}
                            </Button>
                          </TableCell>
                        )}
                      </TableRow>
                    ))}
                  </TableBody>
                </Table>
              </TableCard>
            )}
          </div>

          <div className="flex flex-col gap-3">
            <div className="flex flex-wrap items-center justify-between gap-3">
              <div>
                <h2 className="text-lg font-semibold">{t('calendar.specialTitle')}</h2>
                <p className="text-sm text-muted-foreground">{t('calendar.specialLead')}</p>
              </div>
              {canEdit && (
                <Button
                  onClick={() => {
                    setAddError(undefined)
                    setAddingSpecial({ from: '', to: '', start: '09:00', end: '14:00', name: emptyL() })
                  }}
                >
                  <PlusIcon aria-hidden="true" />
                  {t('calendar.addSpecial')}
                </Button>
              )}
            </div>
            {calendar.specialPeriods.length === 0 ? (
              <EmptyState icon={ClockIcon} title={t('calendar.noSpecial')} />
            ) : (
              <TableCard>
                <Table>
                  <TableCaption className="sr-only">{t('calendar.specialTitle')}</TableCaption>
                  <TableHeader>
                    <TableRow className="hover:bg-transparent">
                      <TableHead>{t('calendar.holidayName')}</TableHead>
                      <TableHead>{t('calendar.holidayDates')}</TableHead>
                      <TableHead>{t('calendar.specialHoursColumn')}</TableHead>
                      <TableHead>{t('calendar.holidayDays')}</TableHead>
                      {canEdit && <TableHead className="text-end">{t('tasks.actions')}</TableHead>}
                    </TableRow>
                  </TableHeader>
                  <TableBody>
                    {calendar.specialPeriods.map((p) => (
                      <TableRow key={p.id}>
                        <TableCell className="font-medium" dir="auto">
                          {l(p.name)}
                        </TableCell>
                        <TableCell className="tabular-nums">{p.from === p.to ? formatDate(p.from) : t('calendar.range', { from: formatDate(p.from), to: formatDate(p.to) })}</TableCell>
                        <TableCell className="tabular-nums" dir="ltr">
                          {toTimeInput(p.start)}–{toTimeInput(p.end)}
                        </TableCell>
                        <TableCell className="tabular-nums">{formatNumber(periodDays(p))}</TableCell>
                        {canEdit && (
                          <TableCell className="text-end">
                            <Button size="sm" variant="ghost" className="text-destructive hover:text-destructive" onClick={() => setRemovingSpecial(p)}>
                              <TrashIcon aria-hidden="true" />
                              {t('calendar.remove')}
                            </Button>
                          </TableCell>
                        )}
                      </TableRow>
                    ))}
                  </TableBody>
                </Table>
              </TableCard>
            )}
          </div>
        </div>
      )}

      <Dialog open={!!adding} onOpenChange={(o) => !o && !busy && setAdding(undefined)}>
        <DialogContent>
          <DialogHeader>
            <DialogTitle>{t('calendar.addHoliday')}</DialogTitle>
            <DialogDescription>{t('calendar.addHolidayLead')}</DialogDescription>
          </DialogHeader>
          {adding && (
            <div className="flex flex-col gap-4">
              <ProblemAlert error={addError} />
              <div className="grid gap-4 sm:grid-cols-2">
                <TextInput id="holiday-from" label={t('calendar.from')} type="date" dir="ltr" isRequired value={adding.from} onChange={(from) => setAdding({ ...adding, from })} />
                <TextInput id="holiday-to" label={t('calendar.to')} hint={t('calendar.toHint')} type="date" dir="ltr" value={adding.to} onChange={(to) => setAdding({ ...adding, to })} />
              </div>
              <LField id="holiday-name" label={t('calendar.holidayName')} isRequired value={adding.name} onChange={(name) => setAdding({ ...adding, name })} />
            </div>
          )}
          <DialogFooter>
            <Button variant="outline" disabled={busy} onClick={() => setAdding(undefined)}>
              {t('common.cancel')}
            </Button>
            <Button disabled={busy || !adding?.from} onClick={() => void addHoliday()}>
              {busy ? <Spinner /> : <PlusIcon aria-hidden="true" />}
              {t('calendar.addHoliday')}
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>

      <Dialog open={!!addingSpecial} onOpenChange={(o) => !o && !busy && setAddingSpecial(undefined)}>
        <DialogContent>
          <DialogHeader>
            <DialogTitle>{t('calendar.addSpecial')}</DialogTitle>
            <DialogDescription>{t('calendar.addSpecialLead')}</DialogDescription>
          </DialogHeader>
          {addingSpecial && (
            <div className="flex flex-col gap-4">
              <ProblemAlert error={addError} />
              <div className="grid gap-4 sm:grid-cols-2">
                <TextInput id="special-from" label={t('calendar.from')} type="date" dir="ltr" isRequired value={addingSpecial.from} onChange={(from) => setAddingSpecial({ ...addingSpecial, from })} />
                <TextInput id="special-to" label={t('calendar.to')} hint={t('calendar.toHint')} type="date" dir="ltr" value={addingSpecial.to} onChange={(to) => setAddingSpecial({ ...addingSpecial, to })} />
                <TextInput id="special-start" label={t('calendar.dayStart')} type="time" dir="ltr" isRequired value={addingSpecial.start} onChange={(start) => setAddingSpecial({ ...addingSpecial, start })} />
                <TextInput
                  id="special-end"
                  label={t('calendar.dayEnd')}
                  type="time"
                  dir="ltr"
                  isRequired
                  value={addingSpecial.end}
                  error={addingSpecial.end && addingSpecial.start && addingSpecial.end <= addingSpecial.start ? t('calendar.dayEndAfterStart') : undefined}
                  onChange={(end) => setAddingSpecial({ ...addingSpecial, end })}
                />
              </div>
              <LField id="special-name" label={t('calendar.specialName')} isRequired value={addingSpecial.name} onChange={(name) => setAddingSpecial({ ...addingSpecial, name })} />
            </div>
          )}
          <DialogFooter>
            <Button variant="outline" disabled={busy} onClick={() => setAddingSpecial(undefined)}>
              {t('common.cancel')}
            </Button>
            <Button
              disabled={busy || !addingSpecial?.from || !addingSpecial.start || !addingSpecial.end || addingSpecial.end <= addingSpecial.start}
              onClick={() => void addSpecial()}
            >
              {busy ? <Spinner /> : <PlusIcon aria-hidden="true" />}
              {t('calendar.addSpecial')}
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>

      <ConfirmDialog
        open={!!removingSpecial}
        onOpenChange={(o) => !o && setRemovingSpecial(undefined)}
        title={t('calendar.removeSpecialTitle')}
        description={removingSpecial ? t('calendar.removeSpecialLead', { name: l(removingSpecial.name) }) : ''}
        confirmLabel={t('calendar.remove')}
        destructive
        busy={busy}
        onConfirm={() => void removeSpecial()}
      />

      <ConfirmDialog
        open={!!removing}
        onOpenChange={(o) => !o && setRemoving(undefined)}
        title={t('calendar.removeTitle')}
        description={removing ? t('calendar.removeLead', { name: l(removing.name) }) : ''}
        confirmLabel={t('calendar.remove')}
        destructive
        busy={busy}
        onConfirm={() => void removeHoliday()}
      />
    </Page>
  )
}
