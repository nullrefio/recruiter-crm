import { screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import type { FollowUpTaskModel } from '../lib/api-types'
import { ApiError } from '../lib/api'
import { makeUser, renderApp, viewerPermissions } from '../test/render'
import TodayPage from './TodayPage'

vi.mock('../lib/api', async (importOriginal) => {
  const actual = await importOriginal<typeof import('../lib/api')>()
  return {
    ...actual,
    api: {
      followUps: vi.fn(),
      followUpSummary: vi.fn(),
      completeFollowUp: vi.fn(),
      messages: vi.fn(),
    },
  }
})
import { api } from '../lib/api'

const task = (over: Partial<FollowUpTaskModel>): FollowUpTaskModel => ({
  followUpTaskId: 't1',
  prospectId: 'p1',
  prospectName: 'Alex Rivera',
  assignedUserId: 'u1',
  assignedUserName: 'Jordan Lee',
  title: 'Call back about locum roles',
  isDone: false,
  dueTimestamp: '2026-10-23T09:00:00',
  ...over,
})
const page = <T,>(items: T[]) => ({
  items,
  totalItems: items.length,
  pageNumber: 1,
  pageSize: 20,
  totalPages: 1,
  sortableFields: [],
  noCount: false,
  noCountLookAhead: 0,
  isLastPage: true,
})

beforeEach(() => {
  vi.mocked(api.followUpSummary).mockResolvedValue({ open: 5, dueToday: 2, overdue: 1 })
  vi.mocked(api.followUps).mockImplementation(async (q) =>
    page(q?.view === 'Overdue' ? [task({})] : []),
  )
  vi.mocked(api.messages).mockResolvedValue(page([]))
})

describe('TodayPage', () => {
  it('shows the summary and the overdue follow-ups with a link to the prospect', async () => {
    renderApp(<TodayPage />)
    expect(await screen.findByText('Call back about locum roles')).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Alex Rivera' })).toHaveAttribute(
      'href',
      '/prospects/p1',
    )
    const tiles = screen.getByLabelText('Follow-up summary')
    expect(tiles).toHaveTextContent('1Overdue')
    expect(tiles).toHaveTextContent('2Due today')
  })

  it('shows an empty state, not placeholder rows, when nothing is due', async () => {
    renderApp(<TodayPage />)
    await screen.findByText('Call back about locum roles')
    expect(screen.getAllByText('Nothing here').length).toBeGreaterThan(0)
    expect(await screen.findByText('No replies yet')).toBeInTheDocument()
  })

  it('shows the real error and a retry when the list fails, never stub rows', async () => {
    vi.mocked(api.followUps).mockRejectedValue(new ApiError(500, 'boom'))
    renderApp(<TodayPage />)
    const alerts = await screen.findAllByRole('alert')
    expect(alerts.length).toBeGreaterThan(0)
    expect(alerts[0]).toHaveTextContent('The server had a problem')
    expect(screen.queryByText('Call back about locum roles')).not.toBeInTheDocument()
    expect(screen.getAllByRole('button', { name: 'Try again' }).length).toBeGreaterThan(0)
  })

  it('completes a follow-up through the API', async () => {
    vi.mocked(api.completeFollowUp).mockResolvedValue(task({ isDone: true }))
    renderApp(<TodayPage />)
    await userEvent.click(
      await screen.findByRole('button', { name: 'Mark done: Call back about locum roles' }),
    )
    expect(api.completeFollowUp).toHaveBeenCalledWith('t1')
  })

  it('disables Mark done for a role that cannot manage follow-ups, but still shows the task', async () => {
    renderApp(<TodayPage />, { user: makeUser(viewerPermissions) })
    const button = await screen.findByRole('button', {
      name: 'Mark done: Call back about locum roles',
    })
    expect(button).toBeDisabled()
  })

  it('does not ask for the outbox when the role cannot see it, and says where replies are', async () => {
    renderApp(<TodayPage />, { user: makeUser(viewerPermissions) })
    expect(await screen.findByText('Replies are in the outbox')).toBeInTheDocument()
    expect(api.messages).not.toHaveBeenCalled()
  })
})
