import { screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { Route, Routes } from 'react-router-dom'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import type { ProspectListModel } from '../lib/api-types'
import { makeUser, renderApp, viewerPermissions } from '../test/render'
import ProspectsPage from './ProspectsPage'

vi.mock('../lib/api', async (importOriginal) => {
  const actual = await importOriginal<typeof import('../lib/api')>()
  return {
    ...actual,
    api: { prospects: vi.fn(), users: vi.fn(), sequences: vi.fn(), enroll: vi.fn() },
  }
})
import { api } from '../lib/api'

const row = (over: Partial<ProspectListModel> = {}): ProspectListModel => ({
  prospectId: 'p1',
  firstName: 'Alex',
  lastName: 'Rivera',
  specialty: 'Family Medicine',
  city: 'Atlanta',
  stateCode: 'GA',
  stage: 'Engaged',
  ownerUserId: 'u1',
  ownerName: 'Jordan Lee',
  stageChangedTimestamp: '2026-10-01T09:00:00',
  ...over,
})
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

function renderPage(
  user = makeUser(['ViewOwnProspects', 'EnrollProspects', 'ViewSequences', 'SourceProspects']),
) {
  return renderApp(
    <Routes>
      <Route path="/prospects" element={<ProspectsPage />} />
    </Routes>,
    { user, route: '/prospects' },
  )
}

beforeEach(() => {
  vi.mocked(api.prospects).mockResolvedValue(page([row()]))
  vi.mocked(api.users).mockResolvedValue(
    page([
      {
        userId: 'u1',
        firstName: 'Jordan',
        lastName: 'Lee',
        email: 'j@example.com',
        role: 'Recruiter',
        isActive: true,
      },
    ]),
  )
  vi.mocked(api.sequences).mockResolvedValue(page([]))
})

describe('ProspectsPage', () => {
  it('lists prospects with their stage badge and a link to the profile', async () => {
    renderPage()
    const link = await screen.findByRole('link', { name: 'Alex Rivera' })
    expect(link).toHaveAttribute('href', '/prospects/p1')
    expect(screen.getByRole('cell', { name: 'Engaged' })).toBeInTheDocument()
    expect(screen.getByText('You can see the prospects you own.')).toBeInTheDocument()
  })

  it('filters by stage through the API, not in the browser', async () => {
    renderPage()
    await screen.findByRole('link', { name: 'Alex Rivera' })
    await userEvent.selectOptions(screen.getByLabelText('Stage'), 'Interested')
    await waitFor(() =>
      expect(api.prospects).toHaveBeenLastCalledWith(
        expect.objectContaining({ stageFilter: ['Interested'] }),
      ),
    )
  })

  it('filters by owner from the user lookup', async () => {
    renderPage()
    await screen.findByRole('link', { name: 'Alex Rivera' })
    await userEvent.selectOptions(await screen.findByLabelText('Owner'), 'u1')
    await waitFor(() =>
      expect(api.prospects).toHaveBeenLastCalledWith(
        expect.objectContaining({ ownerFilter: ['u1'] }),
      ),
    )
  })

  it('searches by name', async () => {
    renderPage()
    await screen.findByRole('link', { name: 'Alex Rivera' })
    await userEvent.type(screen.getByLabelText('Search by name'), 'riv{Enter}')
    await waitFor(() =>
      expect(api.prospects).toHaveBeenLastCalledWith(expect.objectContaining({ search: 'riv' })),
    )
  })

  it('points to Sourcing when there are no prospects at all', async () => {
    vi.mocked(api.prospects).mockResolvedValue(page([]))
    renderPage()
    expect(await screen.findByText('No prospects match')).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Find some in Sourcing' })).toHaveAttribute(
      'href',
      '/sourcing',
    )
  })

  it('says to clear a filter when a filter hides everything', async () => {
    vi.mocked(api.prospects).mockResolvedValue(page([]))
    renderApp(
      <Routes>
        <Route path="/prospects" element={<ProspectsPage />} />
      </Routes>,
      { route: '/prospects?stage=Interested' },
    )
    expect(await screen.findByText('Try clearing a filter.')).toBeInTheDocument()
  })

  it('shows the real error, not an empty list, when loading fails', async () => {
    vi.mocked(api.prospects).mockRejectedValue(new Error('network down'))
    renderPage()
    expect(await screen.findByRole('alert')).toHaveTextContent('network down')
    expect(screen.queryByRole('table')).not.toBeInTheDocument()
  })

  it('offers enrolment only to a role that may enrol, after selecting someone', async () => {
    renderPage()
    expect(screen.queryByRole('checkbox')).not.toBeInTheDocument()
    await userEvent.click(await screen.findByRole('checkbox', { name: 'Select Alex Rivera' }))
    expect(await screen.findByLabelText('Enrol in a sequence')).toBeInTheDocument()
    expect(screen.getByText(/No sequence is switched on/)).toBeInTheDocument()
  })

  it('has no selection column for a role that cannot enrol', async () => {
    renderPage(makeUser(viewerPermissions))
    await screen.findByRole('link', { name: 'Alex Rivera' })
    expect(screen.queryByRole('checkbox')).not.toBeInTheDocument()
  })

  it('keeps showing who was and was not enrolled after the selection clears', async () => {
    vi.mocked(api.sequences).mockResolvedValue(
      page([
        {
          sequenceId: 's1',
          name: 'Physician outreach',
          ownerUserId: 'u1',
          ownerName: 'Jordan Lee',
          isActive: true,
          stepCount: 3,
          liveEnrollmentCount: 0,
          createdTimestamp: '2026-10-01T09:00:00',
        },
      ]),
    )
    vi.mocked(api.enroll).mockResolvedValue({
      items: [{ prospectId: 'p1', enrolled: false, message: 'Already in this sequence.' }],
    } as never)
    renderPage()
    await userEvent.click(await screen.findByRole('checkbox', { name: 'Select Alex Rivera' }))
    await userEvent.selectOptions(await screen.findByLabelText('Sequence'), 's1')
    await userEvent.click(screen.getByRole('button', { name: 'Enrol 1 prospect' }))

    // The selection is cleared, so the enrol bar goes away; the outcome must not go with it.
    const results = await screen.findByRole('list', { name: 'Enrolment results' })
    expect(results).toHaveTextContent('Not enrolled')
    expect(results).toHaveTextContent('Already in this sequence.')
    expect(screen.queryByLabelText('Enrol in a sequence')).not.toBeInTheDocument()

    await userEvent.click(screen.getByRole('button', { name: 'Dismiss' }))
    expect(screen.queryByRole('list', { name: 'Enrolment results' })).not.toBeInTheDocument()
  })

  it('offers a way back when the page asked for is past the end', async () => {
    vi.mocked(api.prospects).mockResolvedValue({
      ...page<ProspectListModel>([]),
      totalItems: 40,
      totalPages: 2,
      pageNumber: 5,
    })
    renderApp(
      <Routes>
        <Route path="/prospects" element={<ProspectsPage />} />
      </Routes>,
      { user: makeUser(viewerPermissions), route: '/prospects?page=5' },
    )
    expect(await screen.findByText('That page is past the end')).toBeInTheDocument()
    // Not the "no prospects at all" message: there are 40.
    expect(screen.queryByText(/You have no prospects yet/)).not.toBeInTheDocument()
    expect(screen.queryByText('No prospects match')).not.toBeInTheDocument()

    vi.mocked(api.prospects).mockClear()
    await userEvent.click(screen.getByRole('button', { name: 'Back to the first page' }))
    await waitFor(() =>
      expect(api.prospects).toHaveBeenCalledWith(expect.objectContaining({ pageNumber: 1 })),
    )
  })
})
