import { describe, expect, it } from 'vitest'
import {
  companions,
  ecosystemFunnel,
  honesty,
  steps,
  values,
  whySeparate,
} from './howItWorksContent'

describe('How it works content', () => {
  const byName = (name: string) => companions.find((c) => c.name === name)

  it('places Recruiter CRM between NpiData and HireHub', () => {
    expect(ecosystemFunnel.map((s) => s.name)).toEqual(['NpiData', 'Recruiter CRM', 'HireHub'])
    expect(ecosystemFunnel.filter((s) => s.current).map((s) => s.name)).toEqual(['Recruiter CRM'])
  })

  it('marks what is built versus planned, honestly', () => {
    expect(byName('NpiData')?.availability).toBe('Built, not yet run live')
    expect(byName('HireHub')?.availability).toBe('Built, not yet run live')
    expect(byName('Job boards')?.availability).toBe('Planned, optional')
    expect(byName('Resume parsers')?.availability).toBe('Planned, optional')
  })

  it('says a practice line is never texted and no personal contact details come from the registry', () => {
    const text = byName('NpiData')?.detail ?? ''
    expect(text).toMatch(/never a personal email or mobile/i)
    expect(text).toMatch(/never texted/i)
  })

  it('explains why it is separate from HireHub, in three reasons', () => {
    expect(whySeparate).toHaveLength(3)
    expect(whySeparate.map((r) => r.body).join(' ')).toMatch(/contact gate/i)
  })

  it('walks through find, consent, reach out, log and hand off', () => {
    expect(steps.map((s) => s.title)).toEqual([
      'Find',
      'Get consent',
      'Reach out',
      'Log everything',
      'Hand off',
    ])
  })

  it('states the value: consent, one gate, logged, clean hand-off', () => {
    expect(values.map((v) => v.title.toLowerCase()).join(' | ')).toMatch(
      /consent.*gate.*logged.*falls/,
    )
  })

  it('is plain about being a proof of concept that sends nothing by default', () => {
    const text = honesty.join(' ')
    expect(text).toMatch(/proof of concept/i)
    expect(text).toMatch(/nothing is actually sent/i)
  })
})
