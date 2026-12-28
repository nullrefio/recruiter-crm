import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it, vi } from 'vitest'
import { ApiError } from '../lib/api'
import { ConfirmDialog } from './ConfirmDialog'

function setup(props: Partial<Parameters<typeof ConfirmDialog>[0]> = {}) {
  const onConfirm = vi.fn()
  const onCancel = vi.fn()
  render(
    <ConfirmDialog
      title="Withdraw consent"
      consequence={<p>No text will be sent to +1 (404) 555-0142 any more.</p>}
      confirmLabel="Withdraw consent"
      onConfirm={onConfirm}
      onCancel={onCancel}
      {...props}
    />,
  )
  return { onConfirm, onCancel }
}

describe('ConfirmDialog', () => {
  it('is an accessible modal dialog named by its title and described by the consequence', () => {
    setup()
    const dialog = screen.getByRole('dialog', { name: 'Withdraw consent' })
    expect(dialog).toHaveAttribute('aria-modal', 'true')
    expect(dialog).toHaveAccessibleDescription(/No text will be sent/)
  })

  it('puts focus on Cancel, so Enter does not confirm by accident', () => {
    setup()
    expect(screen.getByRole('button', { name: 'Cancel' })).toHaveFocus()
  })

  it('confirms and cancels through the buttons', async () => {
    const { onConfirm, onCancel } = setup()
    await userEvent.click(screen.getByRole('button', { name: 'Withdraw consent' }))
    expect(onConfirm).toHaveBeenCalledTimes(1)
    await userEvent.click(screen.getByRole('button', { name: 'Cancel' }))
    expect(onCancel).toHaveBeenCalledTimes(1)
  })

  it('cancels on Escape', async () => {
    const { onCancel } = setup()
    await userEvent.keyboard('{Escape}')
    expect(onCancel).toHaveBeenCalledTimes(1)
  })

  it('disables both buttons while the request runs', () => {
    setup({ busy: true })
    expect(screen.getByRole('button', { name: 'Cancel' })).toBeDisabled()
    expect(screen.getByRole('button', { name: 'Working...' })).toBeDisabled()
  })

  it('shows the real error from a failed request', () => {
    setup({ error: new ApiError(409, 'Already handed off.') })
    expect(screen.getByRole('alert')).toHaveTextContent('Already handed off.')
  })
})
