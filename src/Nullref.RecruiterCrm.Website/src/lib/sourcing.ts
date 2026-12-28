import type { SourcingSearchQuery } from './api-types'

/** The sourcing form as typed: everything is text until it is turned into a query. */
export interface SearchForm {
  lastName: string
  firstName: string
  credentials: string
  states: string
  city: string
  postalCode: string
  nearPostalCode: string
  radiusMiles: string
  taxonomies: string
  specialty: string
  primaryTaxonomyOnly: boolean
}

export const emptyForm: SearchForm = {
  lastName: '',
  firstName: '',
  credentials: '',
  states: '',
  city: '',
  postalCode: '',
  nearPostalCode: '',
  radiusMiles: '',
  taxonomies: '',
  specialty: '',
  primaryTaxonomyOnly: false,
}

export const PAGE_SIZE = 25

/** "md, do ,," becomes ["md", "do"]. */
export function splitList(text: string): string[] {
  return text
    .split(/[,\s]+/)
    .map((x) => x.trim())
    .filter(Boolean)
}

const blank = (text: string): string | undefined => text.trim() || undefined

export function buildQuery(form: SearchForm, pageNumber = 1): SourcingSearchQuery {
  const radius = Number.parseInt(form.radiusMiles, 10)
  const credentials = splitList(form.credentials)
  const states = splitList(form.states).map((s) => s.toUpperCase())
  const taxonomies = splitList(form.taxonomies)
  return {
    pageNumber,
    pageSize: PAGE_SIZE,
    primaryTaxonomyOnly: form.primaryTaxonomyOnly,
    lastName: blank(form.lastName),
    firstName: blank(form.firstName),
    credentialFilter: credentials.length ? credentials : undefined,
    stateFilter: states.length ? states : undefined,
    city: blank(form.city),
    postalCode: blank(form.postalCode),
    nearPostalCode: blank(form.nearPostalCode),
    radiusMiles: Number.isNaN(radius) ? undefined : radius,
    taxonomyFilter: taxonomies.length ? taxonomies : undefined,
    specialty: blank(form.specialty),
  }
}

/** The server needs at least one criterion; the UI says so before asking. */
export function hasCriteria(form: SearchForm): boolean {
  const q = buildQuery(form)
  return !!(
    q.lastName ||
    q.firstName ||
    q.credentialFilter ||
    q.stateFilter ||
    q.city ||
    q.postalCode ||
    q.nearPostalCode ||
    q.taxonomyFilter ||
    q.specialty
  )
}

/** Fills the form from a saved search's query. */
export function formFromQuery(query: SourcingSearchQuery): SearchForm {
  return {
    lastName: query.lastName ?? '',
    firstName: query.firstName ?? '',
    credentials: (query.credentialFilter ?? []).join(', '),
    states: (query.stateFilter ?? []).join(', '),
    city: query.city ?? '',
    postalCode: query.postalCode ?? '',
    nearPostalCode: query.nearPostalCode ?? '',
    radiusMiles: query.radiusMiles != null ? String(query.radiusMiles) : '',
    taxonomies: (query.taxonomyFilter ?? []).join(', '),
    specialty: query.specialty ?? '',
    primaryTaxonomyOnly: query.primaryTaxonomyOnly,
  }
}

/** A short name for an unnamed search, used as the default for "Save this search". */
export function describeForm(form: SearchForm): string {
  const parts = [
    form.specialty,
    form.credentials,
    form.states,
    form.city,
    form.nearPostalCode && `near ${form.nearPostalCode}`,
  ]
    .map((x) => (typeof x === 'string' ? x.trim() : ''))
    .filter(Boolean)
  return parts.join(' ').slice(0, 80)
}
