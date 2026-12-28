import { screen, within } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { renderApp } from '../test/render'
import HowItWorksPage from './HowItWorksPage'

describe('HowItWorksPage (public)', () => {
  it('renders for a signed-out visitor, with a sign-in link', () => {
    renderApp(<HowItWorksPage />, { user: null })
    expect(
      screen.getByRole('heading', { level: 1, name: /How Recruiter CRM works/ }),
    ).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Sign in' })).toHaveAttribute('href', '/login')
  })

  it('does not push a sign-in at someone already signed in', () => {
    renderApp(<HowItWorksPage />)
    expect(screen.queryByRole('link', { name: 'Sign in' })).not.toBeInTheDocument()
  })

  it('shows the ecosystem strip with Recruiter CRM between NpiData and HireHub', () => {
    renderApp(<HowItWorksPage />, { user: null })
    const strip = screen.getByRole('region', { name: 'Where Recruiter CRM fits' })
    const stages = within(strip).getAllByRole('listitem')
    expect(stages.map((li) => li.querySelector('strong')?.textContent)).toEqual([
      'NpiData',
      'Recruiter CRM',
      'HireHub',
    ])
  })

  it('explains the funnel position and why it is separate', () => {
    renderApp(<HowItWorksPage />, { user: null })
    expect(screen.getByRole('heading', { name: 'Where it sits in the funnel' })).toBeInTheDocument()
    expect(
      screen.getByRole('heading', { name: 'Why it is separate from HireHub' }),
    ).toBeInTheDocument()
    expect(screen.getByText('A prospect is not an applicant')).toBeInTheDocument()
  })

  it('labels job boards and resume parsers as planned, and NpiData and HireHub as built but not run live', () => {
    renderApp(<HowItWorksPage />, { user: null })
    const section = screen.getByRole('region', { name: 'The companion sites' })
    expect(within(section).getAllByText('Planned, optional')).toHaveLength(2)
    expect(within(section).getAllByText('Built, not yet run live')).toHaveLength(2)
  })

  it('lists the five steps and is honest that nothing is sent by default', () => {
    renderApp(<HowItWorksPage />, { user: null })
    const steps = screen.getByRole('region', { name: 'Step by step' })
    expect(within(steps).getAllByRole('heading', { level: 3 })).toHaveLength(5)
    expect(screen.getByText(/By default nothing is actually sent/)).toBeInTheDocument()
  })
})
