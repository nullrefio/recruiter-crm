import { screen, within } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { renderApp } from '../test/render'
import HomePage from './HomePage'

describe('HomePage (public)', () => {
  it('opens with the promise and links to How it works and sign-in', () => {
    renderApp(<HomePage />, { user: null })
    expect(
      screen.getByRole('heading', { level: 1, name: /Keep every message defensible/ }),
    ).toBeInTheDocument()
    expect(screen.getAllByRole('link', { name: 'See how it works' })[0]).toHaveAttribute(
      'href',
      '/how-it-works',
    )
    expect(screen.getAllByRole('link', { name: 'Sign in' })[0]).toHaveAttribute('href', '/login')
  })

  it('says it is a proof of concept and that nothing is sent by default', () => {
    renderApp(<HomePage />, { user: null })
    expect(screen.getByText('A proof of concept. Nothing is sent by default.')).toBeInTheDocument()
  })

  it('illustrates the contact gate with a verdict and a reason for each example, and says they are made up', () => {
    renderApp(<HomePage />, { user: null })
    const gate = screen.getByRole('figure', { name: /contact gate/i })
    expect(within(gate).getAllByRole('listitem')).toHaveLength(4)
    expect(within(gate).getAllByText('Can contact')).toHaveLength(1)
    expect(within(gate).getAllByText('Cannot contact')).toHaveLength(3)
    expect(within(gate).getByText(/made-up people/)).toBeInTheDocument()
  })

  it('makes the case in three outcomes and compares the old way with the new', () => {
    renderApp(<HomePage />, { user: null })
    const outcomes = screen.getByRole('region', { name: 'The case for it' })
    expect(within(outcomes).getAllByRole('heading', { level: 3 })).toHaveLength(3)
    const table = screen.getByRole('table', { name: /compared with Recruiter CRM/ })
    expect(within(table).getAllByRole('rowheader').length).toBeGreaterThanOrEqual(5)
  })

  it('walks the five steps and points to the full walkthrough', () => {
    renderApp(<HomePage />, { user: null })
    const flow = screen.getByRole('region', { name: 'How it works' })
    expect(within(flow).getAllByRole('heading', { level: 3 })).toHaveLength(5)
    expect(within(flow).getByRole('link', { name: 'Read the full walkthrough' })).toHaveAttribute(
      'href',
      '/how-it-works',
    )
  })

  it('is honest about what is built, what has not run live and what is still needed', () => {
    renderApp(<HomePage />, { user: null })
    const status = screen.getByRole('region', { name: 'Where it stands today' })
    expect(within(status).getByText('Built')).toBeInTheDocument()
    expect(within(status).getByText('Built, not yet run live')).toBeInTheDocument()
    expect(within(status).getByText('Needed before real use')).toBeInTheDocument()
    expect(within(status).getByText(/A2P 10DLC/)).toBeInTheDocument()
  })
})
