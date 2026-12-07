import { apiJson, type L } from '@/shared'

/* Working calendar (Workflow module): opening hours per weekday, special periods (e.g. Ramadan), holidays and time zone
   for SLAs and timers in working time.
   DTOs: src/Services/Workflow/Dsp.Workflow.Application/Calendar/CalendarUseCases.cs. */

export type DayOfWeek = 'Sunday' | 'Monday' | 'Tuesday' | 'Wednesday' | 'Thursday' | 'Friday' | 'Saturday'

/** Display order: the UAE working week starts on Monday. */
export const WEEK: DayOfWeek[] = ['Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday', 'Sunday']

export interface Holiday {
  id: string
  /** yyyy-MM-dd */
  from: string
  to: string
  name: L
}

/** Opening hours of one weekday; a weekday that is not listed is closed. Times are HH:mm:ss. */
export interface DayHours {
  day: DayOfWeek
  start: string
  end: string
}

/** Different opening hours over a date range (e.g. Ramadan); closed days stay closed. */
export interface SpecialHours {
  id: string
  /** yyyy-MM-dd */
  from: string
  to: string
  /** HH:mm:ss */
  start: string
  end: string
  name: L
}

export interface WorkingCalendar {
  timeZoneId: string
  weeklyHours: DayHours[]
  holidays: Holiday[]
  specialPeriods: SpecialHours[]
  updatedAt: string
  updatedBy: string
}

export interface WorkingCalendarInput {
  timeZoneId: string
  weeklyHours: DayHours[]
}

export const calendarApi = {
  get: (signal?: AbortSignal) => apiJson<WorkingCalendar>('/workflow/calendar', { signal }),
  update: (body: WorkingCalendarInput) => apiJson<WorkingCalendar>('/workflow/calendar', { method: 'PUT', body }),
  addHoliday: (body: { from: string; to?: string | null; name: L }) => apiJson<WorkingCalendar>('/workflow/calendar/holidays', { method: 'POST', body }),
  removeHoliday: (id: string) => apiJson<WorkingCalendar>(`/workflow/calendar/holidays/${encodeURIComponent(id)}`, { method: 'DELETE' }),
  addSpecialHours: (body: { from: string; to?: string | null; start: string; end: string; name: L }) =>
    apiJson<WorkingCalendar>('/workflow/calendar/special-hours', { method: 'POST', body }),
  removeSpecialHours: (id: string) => apiJson<WorkingCalendar>(`/workflow/calendar/special-hours/${encodeURIComponent(id)}`, { method: 'DELETE' }),
}

/** "07:30:00" → "07:30" (input type=time) and back. */
export const toTimeInput = (value: string) => value.slice(0, 5)
export const fromTimeInput = (value: string) => (value.length === 5 ? `${value}:00` : value)
