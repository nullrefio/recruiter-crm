import { render, screen } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { StatusBadge } from './StatusBadge'

describe('StatusBadge', () => {
  it('renders the display text, not the enum name', () => {
    render(<StatusBadge kind="stage" status="HandedOff" />)
    expect(screen.getByText('Handed off')).toBeInTheDocument()
  })

  it('carries its tone as a class and always shows words, so colour is never the only signal', () => {
    const { container } = render(<StatusBadge kind="message" status="Blocked" />)
    const badge = screen.getByText('Blocked')
    expect(badge).toHaveClass('badge', 'tone-warning')
    expect(container.textContent).toBe('Blocked')
  })

  it('renders each of the four kinds', () => {
    render(
      <>
        <StatusBadge kind="stage" status="DoNotContact" />
        <StatusBadge kind="enrollment" status="StoppedByOptOut" />
        <StatusBadge kind="message" status="Delivered" />
        <StatusBadge kind="handoff" status="Failed" />
      </>,
    )
    expect(screen.getByText('Do not contact')).toHaveClass('tone-danger')
    expect(screen.getByText('Stopped by opt-out')).toHaveClass('tone-danger')
    expect(screen.getByText('Delivered')).toHaveClass('tone-success')
    expect(screen.getByText('Failed')).toHaveClass('tone-danger')
  })
})
