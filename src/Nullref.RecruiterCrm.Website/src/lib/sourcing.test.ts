import { describe, expect, it } from 'vitest'
import {
  buildQuery,
  describeForm,
  emptyForm,
  formFromQuery,
  hasCriteria,
  splitList,
} from './sourcing'

describe('sourcing form', () => {
  it('splits lists on commas and spaces and drops blanks', () => {
    expect(splitList('md, do ,,  np')).toEqual(['md', 'do', 'np'])
    expect(splitList('')).toEqual([])
  })

  it('builds a query with paging defaults, upper-cased states and no empty fields', () => {
    const q = buildQuery(
      {
        ...emptyForm,
        specialty: ' family medicine ',
        states: 'ga, fl',
        radiusMiles: '25',
        nearPostalCode: '30301',
      },
      3,
    )
    expect(q).toMatchObject({
      pageNumber: 3,
      pageSize: 25,
      primaryTaxonomyOnly: false,
      specialty: 'family medicine',
      stateFilter: ['GA', 'FL'],
      radiusMiles: 25,
      nearPostalCode: '30301',
    })
    expect(q.lastName).toBeUndefined()
    expect(q.credentialFilter).toBeUndefined()
  })

  it('ignores an unreadable radius', () => {
    expect(buildQuery({ ...emptyForm, radiusMiles: 'far' }).radiusMiles).toBeUndefined()
  })

  it('needs at least one criterion, and paging alone is not one', () => {
    expect(hasCriteria(emptyForm)).toBe(false)
    expect(hasCriteria({ ...emptyForm, primaryTaxonomyOnly: true })).toBe(false)
    expect(hasCriteria({ ...emptyForm, lastName: 'Rivera' })).toBe(true)
    expect(hasCriteria({ ...emptyForm, states: 'GA' })).toBe(true)
  })

  it('round-trips a saved search into the form', () => {
    const form = {
      ...emptyForm,
      specialty: 'cardiology',
      credentials: 'MD, DO',
      states: 'TX',
      radiusMiles: '50',
      nearPostalCode: '75001',
      primaryTaxonomyOnly: true,
    }
    expect(formFromQuery(buildQuery(form))).toEqual({ ...form, credentials: 'MD, DO' })
  })

  it('names an unnamed search from its main filters', () => {
    expect(describeForm({ ...emptyForm, specialty: 'cardiology', states: 'TX' })).toBe(
      'cardiology TX',
    )
  })
})
