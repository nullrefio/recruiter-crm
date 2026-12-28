import { describe, expect, it } from 'vitest'
import { enrollmentLabels, handoffLabels, messageStatusLabels, stageLabels } from './labels'
import { enrollmentView, handoffView, messageView, stageView } from './status'
import type { Tone } from './status'

const tones: Tone[] = ['neutral', 'info', 'success', 'warning', 'danger', 'muted']

describe('status badge mapping', () => {
  it('maps every prospect stage to its display name and a known tone', () => {
    for (const stage of Object.keys(stageLabels) as (keyof typeof stageLabels)[]) {
      const view = stageView(stage)
      expect(view.text).toBe(stageLabels[stage])
      expect(tones).toContain(view.tone)
    }
  })

  it('maps every enrolment, message and hand-off status', () => {
    for (const s of Object.keys(enrollmentLabels) as (keyof typeof enrollmentLabels)[]) {
      expect(enrollmentView(s).text).toBe(enrollmentLabels[s])
    }
    for (const s of Object.keys(messageStatusLabels) as (keyof typeof messageStatusLabels)[]) {
      expect(messageView(s).text).toBe(messageStatusLabels[s])
    }
    for (const s of Object.keys(handoffLabels) as (keyof typeof handoffLabels)[]) {
      expect(handoffView(s).text).toBe(handoffLabels[s])
    }
  })

  it('uses words a person reads, not enum names', () => {
    expect(stageView('HandedOff').text).toBe('Handed off')
    expect(stageView('DoNotContact').text).toBe('Do not contact')
    expect(enrollmentView('StoppedByReply').text).toBe('Stopped by reply')
  })

  it('keeps the tones that matter: danger for do-not-contact, failures and opt-outs', () => {
    expect(stageView('DoNotContact').tone).toBe('danger')
    expect(messageView('Failed').tone).toBe('danger')
    expect(enrollmentView('StoppedByOptOut').tone).toBe('danger')
    expect(handoffView('Failed').tone).toBe('danger')
  })

  it('shows a blocked message as a warning, a delivered one and a synced hand-off as success', () => {
    expect(messageView('Blocked').tone).toBe('warning')
    expect(messageView('Delivered').tone).toBe('success')
    expect(handoffView('Synced').tone).toBe('success')
    expect(handoffView('Queued').tone).toBe('warning')
    expect(enrollmentView('Paused').tone).toBe('warning')
  })
})
