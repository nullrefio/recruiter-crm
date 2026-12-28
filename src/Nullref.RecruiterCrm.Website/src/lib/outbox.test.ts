import { describe, expect, it } from 'vitest'
import { isLogOnly } from './outbox'

describe('log-only provider detection', () => {
  it('treats LogOnly in any spelling, or no provider at all, as not sent', () => {
    for (const name of ['LogOnly', 'logonly', 'Log-Only', 'log only', null, undefined, '']) {
      expect(isLogOnly(name)).toBe(true)
    }
  })
  it('treats a real provider as sent', () => {
    for (const name of ['Twilio', 'Amazon SES', 'Ses']) expect(isLogOnly(name)).toBe(false)
  })
})
