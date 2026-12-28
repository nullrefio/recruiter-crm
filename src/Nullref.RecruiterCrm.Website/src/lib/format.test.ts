import { describe, expect, it } from 'vitest'
import {
  formatClock,
  formatDate,
  formatDateTime,
  formatDelay,
  formatPhone,
  parseLocal,
  pluralise,
} from './format'

describe('format', () => {
  it('shows a LocalDateTime as written, with no zone shift', () => {
    expect(formatDateTime('2026-10-24T14:30:00')).toBe('Oct 24, 2026, 2:30 PM')
    expect(formatDateTime('2026-01-01T00:05:00')).toBe('Jan 1, 2026, 12:05 AM')
    expect(formatDate('2026-12-31T23:59:59')).toBe('Dec 31, 2026')
  })
  it('returns an empty string for no value or an unreadable one', () => {
    expect(formatDateTime(null)).toBe('')
    expect(formatDateTime(undefined)).toBe('')
    expect(formatDateTime('not a date')).toBe('')
    expect(parseLocal('')).toBeNull()
  })
  it('formats clock hours on a 12-hour dial', () => {
    expect(formatClock(0)).toBe('12:00 AM')
    expect(formatClock(12)).toBe('12:00 PM')
    expect(formatClock(13, 5)).toBe('1:05 PM')
    expect(formatClock(24)).toBe('12:00 AM')
  })
  it('formats a US E.164 phone and leaves others alone', () => {
    expect(formatPhone('+14045550142')).toBe('+1 (404) 555-0142')
    expect(formatPhone('+442071838750')).toBe('+442071838750')
  })
  it('pluralises', () => {
    expect(pluralise(1, 'step')).toBe('1 step')
    expect(pluralise(2, 'step')).toBe('2 steps')
    expect(pluralise(0, 'person', 'people')).toBe('0 people')
  })
  it('describes a delay in days and hours', () => {
    expect(formatDelay(0)).toBe('immediately')
    expect(formatDelay(1)).toBe('1 hour')
    expect(formatDelay(24)).toBe('1 day')
    expect(formatDelay(52)).toBe('2 days 4 hours')
  })
})
