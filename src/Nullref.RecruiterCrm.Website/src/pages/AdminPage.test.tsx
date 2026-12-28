import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import type { SuppressionModel } from '../lib/api-types'
import { adminPermissions, makeUser, renderApp } from '../test/render'
import AdminPage from './AdminPage'

vi.mock('../lib/api', async (importOriginal) => {
  const actual = await importOriginal<typeof import('../lib/api')>()
  return {
    ...actual,
    api: {
      messagingStatus: vi.fn(),
      suppressions: vi.fn(),
      createSuppression: vi.fn(),
      deleteSuppression: vi.fn(),
      roles: vi.fn(),
      users: vi.fn(),
    },
  }
})
import { api } from '../lib/api'

const entry: SuppressionModel = {
  suppressionId: 's1',
  type: 'Phone',
  normalizedValue: '+14045550142',
  reason: 'OptOut',
  createdTimestamp: '2026-10-20T08:00:00',
}
const page = <T,>(items: T[]) => ({
  items,
  totalItems: items.length,
  pageNumber: 1,
  pageSize: 25,
  totalPages: 1,
  sortableFields: [],
  noCount: false,
  noCountLookAhead: 0,
  isLastPage: true,
})
const admin = makeUser(adminPermissions, { role: 'Admin' })

beforeEach(() => {
  vi.mocked(api.messagingStatus).mockResolvedValue({
    smsEnabled: false,
    emailEnabled: false,
    smsProvider: 'LogOnly',
    emailProvider: 'LogOnly',
    smsProviderConfigured: false,
    emailProviderConfigured: false,
    unsubscribeConfigured: false,
    postalAddressConfigured: false,
    notice: 'Messages are written to the log only.',
  })
  vi.mocked(api.suppressions).mockResolvedValue(page([entry]))
  vi.mocked(api.roles).mockResolvedValue({
    items: [{ role: 'Viewer', permissions: ['ViewOwnProspects'] }],
  })
  vi.mocked(api.users).mockResolvedValue(page([]))
})

describe('AdminPage', () => {
  it('shows the kill switches read-only, with the explanation that they are configuration', async () => {
    renderApp(<AdminPage />, { user: admin })
    expect(await screen.findByText(/server configuration/i)).toBeInTheDocument()
    expect(await screen.findAllByText('Off: log-only')).toHaveLength(2)
    expect(await screen.findByText('Messages are written to the log only.')).toBeInTheDocument()
    const panel = screen.getByRole('tabpanel')
    expect(within(panel).queryByRole('checkbox')).not.toBeInTheDocument()
    expect(within(panel).queryByRole('switch')).not.toBeInTheDocument()
  })

  it('flags real sending clearly when the API reports it on', async () => {
    vi.mocked(api.messagingStatus).mockResolvedValue({
      ...(await api.messagingStatus()),
      smsEnabled: true,
      smsProvider: 'Twilio',
    })
    renderApp(<AdminPage />, { user: admin })
    expect(await screen.findByText('Real sending ON')).toBeInTheDocument()
  })

  it('hides the suppression and people tabs from a role without those permissions', async () => {
    renderApp(<AdminPage />, { user: makeUser(['ManageSettings']) })
    await screen.findByText(/server configuration/i)
    expect(screen.queryByRole('tab', { name: 'Suppression list' })).not.toBeInTheDocument()
    expect(screen.getByRole('tab', { name: 'Roles and people' })).toBeInTheDocument()
  })

  it('adds to the suppression list', async () => {
    vi.mocked(api.createSuppression).mockResolvedValue(entry)
    renderApp(<AdminPage />, { user: admin })
    await userEvent.click(await screen.findByRole('tab', { name: 'Suppression list' }))
    await userEvent.type(screen.getByLabelText('Email address'), 'stop@example.com')
    await userEvent.click(screen.getByRole('button', { name: 'Add to list' }))
    expect(api.createSuppression).toHaveBeenCalledWith({
      type: 'Email',
      value: 'stop@example.com',
      reason: 'Manual',
      detail: undefined,
    })
  })

  it('confirms before removing an entry and states the consequence', async () => {
    vi.mocked(api.deleteSuppression).mockResolvedValue(undefined)
    renderApp(<AdminPage />, { user: admin })
    await userEvent.click(await screen.findByRole('tab', { name: 'Suppression list' }))
    await userEvent.click(await screen.findByRole('button', { name: 'Remove +14045550142' }))
    const dialog = screen.getByRole('dialog', { name: 'Remove from the suppression list' })
    expect(dialog).toHaveTextContent('can be messaged again')
    expect(dialog).toHaveTextContent('may breach their request')
    expect(api.deleteSuppression).not.toHaveBeenCalled()
    await userEvent.click(within(dialog).getByRole('button', { name: 'Remove from list' }))
    expect(api.deleteSuppression).toHaveBeenCalledWith('s1')
  })

  it('shows an empty state for an empty list', async () => {
    vi.mocked(api.suppressions).mockResolvedValue(page([]))
    renderApp(<AdminPage />, { user: admin })
    await userEvent.click(await screen.findByRole('tab', { name: 'Suppression list' }))
    expect(await screen.findByText('Nothing on the list')).toBeInTheDocument()
  })
})
