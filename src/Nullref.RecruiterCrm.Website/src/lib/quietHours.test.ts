import { describe, expect, it } from 'vitest'
import {
  clockIn,
  describeQuietHours,
  formatSendWindow,
  isQuietHour,
  QUIET_END_HOUR,
  QUIET_START_HOUR,
} from './quietHours'

// 2026-10-24 is during US daylight saving time (ends 2026-11-01): New York is UTC-4, Los Angeles UTC-7.
const at = (utc: string) => new Date(`${utc}Z`)

describe('quiet hours display', () => {
  it('mirrors the server window of 8:00 to 21:00', () => {
    expect(QUIET_START_HOUR).toBe(8)
    expect(QUIET_END_HOUR).toBe(21)
  })

  it('treats before 8 and from 21 as quiet', () => {
    expect(isQuietHour(7)).toBe(true)
    expect(isQuietHour(8)).toBe(false)
    expect(isQuietHour(20)).toBe(false)
    expect(isQuietHour(21)).toBe(true)
    expect(isQuietHour(0)).toBe(true)
  })

  it('reads the wall clock in the prospect time zone, not the browser zone', () => {
    const clock = clockIn('America/New_York', at('2026-10-24T12:30:00'))
    expect(clock).toMatchObject({ hour: 8, minute: 30, label: '8:30 AM' })
    expect(clockIn('America/Los_Angeles', at('2026-10-24T12:30:00'))).toMatchObject({
      hour: 5,
      label: '5:30 AM',
    })
  })

  it('shows midnight as 12:00 AM, not hour 24', () => {
    expect(clockIn('UTC', at('2026-10-24T00:05:00'))).toMatchObject({ hour: 0, label: '12:05 AM' })
  })

  it('says it is quiet and when sending resumes', () => {
    const view = describeQuietHours('America/Los_Angeles', at('2026-10-24T12:30:00'))
    expect(view).toMatchObject({ known: true, quiet: true })
    expect(view.text).toContain('5:30 AM')
    expect(view.text).toContain('quiet hours')
    expect(view.text).toContain('8:00 AM')
  })

  it('says messages can go out during the day', () => {
    const view = describeQuietHours('America/New_York', at('2026-10-24T18:00:00'))
    expect(view).toMatchObject({ known: true, quiet: false })
    expect(view.text).toContain('2:00 PM')
    expect(view.text).toContain('8:00 AM to 9:00 PM')
  })

  it('states, rather than guesses, when the zone is missing or unknown', () => {
    for (const zone of [null, undefined, '', 'Not/AZone']) {
      const view = describeQuietHours(zone, at('2026-10-24T18:00:00'))
      expect(view.known).toBe(false)
      expect(view.text).toContain('Time zone unknown')
    }
  })

  describe('formatSendWindow', () => {
    it('formats a normal window', () => {
      expect(formatSendWindow(9, 17)).toBe('9:00 AM to 5:00 PM')
    })
    it('treats midnight to midnight as any time of day', () => {
      expect(formatSendWindow(0, 24)).toBe('any time of day')
    })
    it('shows an end hour of 24 as 12:00 AM', () => {
      expect(formatSendWindow(12, 24)).toBe('12:00 PM to 12:00 AM')
    })
  })
})
