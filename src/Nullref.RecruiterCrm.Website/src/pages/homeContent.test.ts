import { describe, expect, it } from 'vitest'
import { steps } from './howItWorksContent'
import { contrasts, controls, flow, gateExamples, measures, outcomes, status } from './homeContent'

describe('Home content', () => {
  it('uses the same five step titles as How it works', () => {
    expect(flow.map((s) => s.title)).toEqual(steps.map((s) => s.title))
  })

  it('shows one allowed example and three refusals, each with a reason', () => {
    expect(gateExamples.filter((e) => e.allowed)).toHaveLength(1)
    expect(gateExamples.filter((e) => !e.allowed)).toHaveLength(3)
    expect(gateExamples.every((e) => e.reason.length > 20)).toBe(true)
  })

  it('states the quiet-hours window and the practice-line rule as the product has them', () => {
    const text = gateExamples.map((e) => e.reason).join(' ')
    expect(text).toMatch(/8:00 am and 9:00 pm/)
    expect(text).toMatch(/practice line is never texted/)
  })

  it('has three outcomes, a before and after for every topic, and four controls', () => {
    expect(outcomes).toHaveLength(3)
    expect(contrasts.every((c) => c.before && c.after)).toBe(true)
    expect(controls).toHaveLength(4)
  })

  it('claims no results and no figures anywhere', () => {
    const everything = JSON.stringify({ outcomes, contrasts, controls, measures, status })
    expect(everything).not.toMatch(/\d+\s?%/)
    expect(everything).not.toMatch(/\$\s?\d/)
    expect(everything).not.toMatch(/\d+x\b/i)
  })

  it('keeps the readiness statuses honest: nothing has run live, texting is not yet registered', () => {
    expect(status.map((s) => s.status)).toEqual([
      'Built',
      'Built, not yet run live',
      'Needed before real use',
    ])
    expect(status[1].body).toMatch(/No real message has been sent/)
    expect(status[2].body).toMatch(/A2P 10DLC/)
    expect(status[2].body).toMatch(/Legal review/)
  })
})
