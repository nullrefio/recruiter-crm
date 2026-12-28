import { formatClock } from './format'

/**
 * Quiet hours are enforced by the server's contact gate: no text or email before 8:00 or from 21:00 in
 * the PROSPECT's time zone. This file only SHOWS that window; it never decides whether to send. The
 * numbers mirror `QuietHours` in the Infrastructure project.
 */
export const QUIET_START_HOUR = 8
export const QUIET_END_HOUR = 21

export interface LocalClock {
  hour: number
  minute: number
  /** "7:42 AM" */
  label: string
}

/** The wall-clock time in an IANA zone at `now`, or null for a missing or unknown zone. */
export function clockIn(timeZoneId: string | null | undefined, now: Date): LocalClock | null {
  if (!timeZoneId) return null
  try {
    const parts = new Intl.DateTimeFormat('en-US', {
      timeZone: timeZoneId,
      hour: 'numeric',
      minute: 'numeric',
      hourCycle: 'h23',
    }).formatToParts(now)
    const hour = Number(parts.find((x) => x.type === 'hour')?.value)
    const minute = Number(parts.find((x) => x.type === 'minute')?.value)
    if (Number.isNaN(hour) || Number.isNaN(minute)) return null
    return { hour: hour % 24, minute, label: formatClock(hour % 24, minute) }
  } catch {
    return null
  }
}

export function isQuietHour(hour: number): boolean {
  return hour < QUIET_START_HOUR || hour >= QUIET_END_HOUR
}

export interface QuietHoursView {
  known: boolean
  quiet: boolean
  /** One sentence for the profile, never empty. */
  text: string
}

/** What to say about a prospect's local time. Unknown zone is stated, never guessed. */
export function describeQuietHours(
  timeZoneId: string | null | undefined,
  now: Date = new Date(),
): QuietHoursView {
  const clock = clockIn(timeZoneId, now)
  const window = `${formatClock(QUIET_START_HOUR)} to ${formatClock(QUIET_END_HOUR)}`
  if (!clock) {
    return {
      known: false,
      quiet: false,
      text: `Time zone unknown, so quiet hours cannot be checked. Messages are only sent between ${window} local time.`,
    }
  }
  const quiet = isQuietHour(clock.hour)
  return {
    known: true,
    quiet,
    text: quiet
      ? `It is ${clock.label} for this prospect: quiet hours. Nothing is sent until ${formatClock(QUIET_START_HOUR)}.`
      : `It is ${clock.label} for this prospect. Messages go out between ${window} their time.`,
  }
}

/** "9:00 AM to 5:00 PM" for a sequence step's send window (end hour 24 is midnight). */
export function formatSendWindow(startHour: number, endHour: number): string {
  if (startHour === 0 && endHour === 24) return 'any time of day'
  return `${formatClock(startHour)} to ${formatClock(endHour % 24)}`
}
