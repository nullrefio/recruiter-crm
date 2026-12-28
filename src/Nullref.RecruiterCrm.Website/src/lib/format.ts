import type { LocalDateTime } from './api-types'

/**
 * `LocalDateTime` values arrive as "2026-10-24T14:30:00" with no offset. They are wall-clock times
 * and are shown as written; they are never passed through `new Date(string)`, which would read them
 * in the browser's zone and could move them across a day.
 */
const PATTERN = /^(\d{4})-(\d{2})-(\d{2})(?:[T ](\d{2}):(\d{2}))?/

export interface LocalParts {
  year: number
  month: number
  day: number
  hour: number
  minute: number
}

export function parseLocal(value: LocalDateTime | null | undefined): LocalParts | null {
  if (!value) return null
  const m = PATTERN.exec(value)
  if (!m) return null
  return {
    year: Number(m[1]),
    month: Number(m[2]),
    day: Number(m[3]),
    hour: m[4] ? Number(m[4]) : 0,
    minute: m[5] ? Number(m[5]) : 0,
  }
}

const MONTHS = ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec']

export function formatClock(hour: number, minute = 0): string {
  const h12 = hour % 12 === 0 ? 12 : hour % 12
  const suffix = hour % 24 >= 12 ? 'PM' : 'AM'
  return `${h12}:${String(minute).padStart(2, '0')} ${suffix}`
}

/** "Oct 24, 2026, 2:30 PM". Empty string when there is no value. */
export function formatDateTime(value: LocalDateTime | null | undefined): string {
  const p = parseLocal(value)
  if (!p) return ''
  return `${MONTHS[p.month - 1]} ${p.day}, ${p.year}, ${formatClock(p.hour, p.minute)}`
}

/** "Oct 24, 2026". */
export function formatDate(value: LocalDateTime | null | undefined): string {
  const p = parseLocal(value)
  if (!p) return ''
  return `${MONTHS[p.month - 1]} ${p.day}, ${p.year}`
}

export function fullName(first: string, last: string): string {
  return `${first} ${last}`.trim()
}

/** "+1 (404) 555-0142" for an E.164 US number; anything else is returned as given. */
export function formatPhone(value: string): string {
  const m = /^\+1(\d{3})(\d{3})(\d{4})$/.exec(value)
  return m ? `+1 (${m[1]}) ${m[2]}-${m[3]}` : value
}

export function pluralise(count: number, singular: string, plural = `${singular}s`): string {
  return `${count} ${count === 1 ? singular : plural}`
}

/** "2 hours", "1 day", "3 days 4 hours" for a delay in hours. */
export function formatDelay(hours: number): string {
  if (hours <= 0) return 'immediately'
  const days = Math.floor(hours / 24)
  const rest = hours % 24
  const parts: string[] = []
  if (days > 0) parts.push(pluralise(days, 'day'))
  if (rest > 0) parts.push(pluralise(rest, 'hour'))
  return parts.join(' ')
}

/** Today's date as "yyyy-MM-ddTHH:mm:00" in the browser's zone, for a datetime-local default. */
export function toLocalInput(date: Date): string {
  const pad = (n: number) => String(n).padStart(2, '0')
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}T${pad(date.getHours())}:${pad(date.getMinutes())}`
}
