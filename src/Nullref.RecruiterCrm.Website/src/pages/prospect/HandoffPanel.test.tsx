import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import type { ContactPointModel, HandoffModel, ProspectModel } from '../../lib/api-types'
import { ApiError } from '../../lib/api'
import { makeUser, renderApp, viewerPermissions } from '../../test/render'
import { HandoffPanel } from './HandoffPanel'

vi.mock('../../lib/api', async (importOriginal) => {
  const actual = await importOriginal<typeof import('../../lib/api')>()
  return {
    ...actual,
    api: { handoff: vi.fn(), handOff: vi.fn(), retryHandoff: vi.fn(), prospect: vi.fn() },
  }
})
import { api } from '../../lib/api'

const email: ContactPointModel = {
  contactPointId: 'c1',
  prospectId: 'p1',
  type: 'Email',
  kind: 'Personal',
  value: 'alex@example.com',
  source: 'Entered',
  isVerified: false,
  isPrimary: true,
  isActive: true,
  isSuppressed: false,
}
const prospect = (over: Partial<ProspectModel> = {}): ProspectModel => ({
  prospectId: 'p1',
  firstName: 'Alex',
  lastName: 'Rivera',
  ownerUserId: 'u1',
  ownerName: 'Jordan Lee',
  stage: 'Interested',
  contactPoints: [email],
  ...over,
})
const handoff = (over: Partial<HandoffModel> = {}): HandoffModel => ({
  handoffId: 'h1',
  prospectId: 'p1',
  handedOffByUserId: 'u1',
  handedOffTimestamp: '2026-10-24T10:00:00',
  syncStatus: 'Queued',
  syncAttemptCount: 0,
  ...over,
})

beforeEach(() => {
  vi.mocked(api.handoff).mockRejectedValue(new ApiError(404, 'Not found'))
})

describe('HandoffPanel', () => {
  it('treats a 404 as "not handed off" and offers the hand-off', async () => {
    renderApp(<HandoffPanel prospect={prospect()} />)
    expect(await screen.findByText(/Not handed off/)).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Hand off to HireHub' })).toBeEnabled()
  })

  it('disables the button and says why when there is no personal email', async () => {
    renderApp(<HandoffPanel prospect={prospect({ contactPoints: [] })} />)
    expect(await screen.findByText(/Add an active personal email first/)).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Hand off to HireHub' })).toBeDisabled()
  })

  it('does not offer the button to a role that cannot hand off', async () => {
    renderApp(<HandoffPanel prospect={prospect()} />, { user: makeUser(viewerPermissions) })
    expect(await screen.findByText(/Your role cannot hand off/)).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Hand off to HireHub' })).not.toBeInTheDocument()
  })

  it('asks for confirmation that states the real consequence, and calls nothing until confirmed', async () => {
    renderApp(<HandoffPanel prospect={prospect()} />)
    await userEvent.click(await screen.findByRole('button', { name: 'Hand off to HireHub' }))
    const dialog = screen.getByRole('dialog', { name: 'Hand off to HireHub' })
    expect(dialog).toHaveTextContent('only their name, personal email and phone')
    expect(dialog).toHaveTextContent('Every sequence they are in ends')
    expect(dialog).toHaveTextContent('does not message the prospect')
    expect(api.handOff).not.toHaveBeenCalled()
  })

  it('cancelling the dialog does not hand off', async () => {
    renderApp(<HandoffPanel prospect={prospect()} />)
    await userEvent.click(await screen.findByRole('button', { name: 'Hand off to HireHub' }))
    await userEvent.click(
      within(screen.getByRole('dialog')).getByRole('button', { name: 'Cancel' }),
    )
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
    expect(api.handOff).not.toHaveBeenCalled()
  })

  it('hands off once confirmed', async () => {
    vi.mocked(api.handOff).mockResolvedValue(handoff())
    renderApp(<HandoffPanel prospect={prospect()} />)
    await userEvent.click(await screen.findByRole('button', { name: 'Hand off to HireHub' }))
    await userEvent.click(
      within(screen.getByRole('dialog')).getByRole('button', { name: 'Hand off' }),
    )
    expect(api.handOff).toHaveBeenCalledWith('p1')
  })

  it('shows a queued hand-off as not yet at HireHub', async () => {
    vi.mocked(api.handoff).mockResolvedValue(handoff())
    renderApp(<HandoffPanel prospect={prospect({ stage: 'HandedOff' })} />)
    expect(await screen.findByText('Queued')).toBeInTheDocument()
    expect(screen.getByText(/Nothing has reached HireHub yet/)).toBeInTheDocument()
  })

  it('shows a failed hand-off with its error and a retry', async () => {
    vi.mocked(api.handoff).mockResolvedValue(
      handoff({ syncStatus: 'Failed', syncAttemptCount: 3, lastError: 'HireHub said no' }),
    )
    vi.mocked(api.retryHandoff).mockResolvedValue(handoff())
    renderApp(<HandoffPanel prospect={prospect({ stage: 'HandedOff' })} />)
    expect(await screen.findByText(/Last error: HireHub said no/)).toBeInTheDocument()
    await userEvent.click(screen.getByRole('button', { name: 'Retry the push' }))
    expect(api.retryHandoff).toHaveBeenCalledWith('p1')
  })

  it('shows a real error, not "not handed off", when the status cannot be read', async () => {
    vi.mocked(api.handoff).mockRejectedValue(new ApiError(500, 'boom'))
    renderApp(<HandoffPanel prospect={prospect()} />)
    expect(await screen.findByRole('alert')).toHaveTextContent('The server had a problem')
    expect(screen.queryByText(/Not handed off/)).not.toBeInTheDocument()
  })
})
