import { describe, expect, it } from 'vitest'
import type { ContactPointModel, ProspectModel } from './api-types'
import { handoffBlocker, stageLockReason } from './prospectRules'

const point = (over: Partial<ContactPointModel>): ContactPointModel => ({
  contactPointId: 'c1',
  prospectId: 'p1',
  type: 'Email',
  kind: 'Personal',
  value: 'a@example.com',
  source: 'Entered',
  isVerified: false,
  isPrimary: true,
  isActive: true,
  isSuppressed: false,
  ...over,
})
const prospect = (over: Partial<ProspectModel>): ProspectModel => ({
  prospectId: 'p1',
  firstName: 'Alex',
  lastName: 'Rivera',
  ownerUserId: 'u1',
  ownerName: 'Owner',
  stage: 'Interested',
  contactPoints: [point({})],
  ...over,
})

describe('hand-off rules mirrored from the server', () => {
  it('allows an interested prospect with an active personal email', () => {
    expect(handoffBlocker(prospect({}))).toBeNull()
  })
  it('blocks do not contact and already handed off', () => {
    expect(handoffBlocker(prospect({ stage: 'DoNotContact' }))).toMatch(/do not contact/i)
    expect(handoffBlocker(prospect({ stage: 'HandedOff' }))).toMatch(/already/i)
  })
  it('needs an ACTIVE PERSONAL EMAIL: a practice email, a phone or an inactive one do not count', () => {
    for (const contactPoints of [
      [],
      [point({ kind: 'Practice' })],
      [point({ type: 'Phone', value: '+14045550142' })],
      [point({ isActive: false })],
    ]) {
      expect(handoffBlocker(prospect({ contactPoints }))).toMatch(/personal email/i)
    }
  })
})

describe('stage lock', () => {
  it('locks a handed-off prospect', () => {
    expect(stageLockReason('HandedOff', true)).not.toBeNull()
  })
  it('lets only someone with the suppression permission leave do not contact', () => {
    expect(stageLockReason('DoNotContact', false)).not.toBeNull()
    expect(stageLockReason('DoNotContact', true)).toBeNull()
  })
  it('leaves other stages open', () => {
    expect(stageLockReason('Engaged', false)).toBeNull()
  })
})
