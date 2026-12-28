import { screen } from '@testing-library/react'
import { Route, Routes } from 'react-router-dom'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError } from '../lib/api'
import type { ProspectModel } from '../lib/api-types'
import { makeUser, renderApp, viewerPermissions } from '../test/render'
import ProspectPage from './ProspectPage'

vi.mock('../lib/api', async (importOriginal) => {
  const actual = await importOriginal<typeof import('../lib/api')>()
  return {
    ...actual,
    api: {
      prospect: vi.fn(),
      contactability: vi.fn(),
      consents: vi.fn(),
      activities: vi.fn(),
      handoff: vi.fn(),
      enrollments: vi.fn(),
      followUps: vi.fn(),
      users: vi.fn(),
    },
  }
})
import { api } from '../lib/api'

const page = <T,>(items: T[]) => ({
  items,
  totalItems: items.length,
  pageNumber: 1,
  pageSize: 50,
  totalPages: 1,
  sortableFields: [],
  noCount: false,
  noCountLookAhead: 0,
  isLastPage: true,
})
const prospect: ProspectModel = {
  prospectId: 'p1',
  firstName: 'Alex',
  lastName: 'Rivera',
  npi: '1000000001',
  profession: 'Physician',
  specialty: 'Family Medicine',
  city: 'Atlanta',
  stateCode: 'GA',
  timeZoneId: 'America/New_York',
  ownerUserId: 'u1',
  ownerName: 'Jordan Lee',
  stage: 'Engaged',
  contactPoints: [
    {
      contactPointId: 'c1',
      prospectId: 'p1',
      type: 'Phone',
      kind: 'Practice',
      value: '+14045550142',
      source: 'Nppes',
      isVerified: false,
      isPrimary: false,
      isActive: true,
      isSuppressed: false,
    },
  ],
}

function renderProspect(
  user = makeUser([
    'ViewOwnProspects',
    'EditProspects',
    'ManageConsent',
    'LogActivity',
    'ManageFollowUps',
    'ViewSequences',
    'EnrollProspects',
    'HandOffProspects',
  ]),
) {
  return renderApp(
    <Routes>
      <Route path="/prospects/:prospectId" element={<ProspectPage />} />
    </Routes>,
    { user, route: '/prospects/p1' },
  )
}

beforeEach(() => {
  vi.mocked(api.prospect).mockResolvedValue(prospect)
  vi.mocked(api.contactability).mockResolvedValue({
    prospectId: 'p1',
    sms: {
      allowed: false,
      reason: 'PracticeLineNotTextable',
      channel: 'Sms',
      message: 'A practice line is never texted.',
    },
    email: {
      allowed: false,
      reason: 'NoContactPoint',
      channel: 'Email',
      message: 'There is no email address.',
    },
  })
  vi.mocked(api.consents).mockResolvedValue({ items: [] })
  vi.mocked(api.activities).mockResolvedValue(
    page([
      {
        activityId: 'a1',
        prospectId: 'p1',
        type: 'Call',
        direction: 'Outbound',
        subject: 'Intro call',
        outcome: 'Left voicemail',
        occurredTimestamp: '2026-10-22T10:00:00',
        loggedByName: 'Jordan Lee',
      },
    ]),
  )
  vi.mocked(api.handoff).mockRejectedValue(new ApiError(404, 'none'))
  vi.mocked(api.enrollments).mockResolvedValue(page([]))
  vi.mocked(api.followUps).mockResolvedValue(page([]))
  vi.mocked(api.users).mockResolvedValue(page([]))
})

describe('ProspectPage', () => {
  it('shows the profile header with stage, owner and NPI', async () => {
    renderProspect()
    expect(
      await screen.findByRole('heading', { level: 1, name: 'Alex Rivera' }),
    ).toBeInTheDocument()
    expect(screen.getByText('1000000001')).toBeInTheDocument()
    expect(screen.getAllByText('Jordan Lee').length).toBeGreaterThan(0)
  })

  it('shows what the contact gate says for each channel, with its reason', async () => {
    renderProspect()
    expect(await screen.findByText('A practice line is never texted.')).toBeInTheDocument()
    expect(screen.getByText('There is no email address.')).toBeInTheDocument()
    expect(screen.getAllByText('Cannot contact')).toHaveLength(2)
    expect(screen.getByText('Practice line cannot be texted')).toBeInTheDocument()
  })

  it('labels a practice phone as never texted', async () => {
    renderProspect()
    expect(await screen.findByText('Never texted')).toBeInTheDocument()
    expect(screen.getByText('+1 (404) 555-0142')).toBeInTheDocument()
  })

  it("shows the quiet-hours line for the prospect's own time zone", async () => {
    renderProspect()
    expect(await screen.findByText(/for this prospect/)).toBeInTheDocument()
  })

  it('shows the timeline from the activity log', async () => {
    renderProspect()
    expect(await screen.findByText('Intro call')).toBeInTheDocument()
    expect(screen.getByText(/Outcome: Left voicemail/)).toBeInTheDocument()
  })

  it('says there is no consent rather than implying it', async () => {
    renderProspect()
    expect(await screen.findByText(/No consent is recorded/)).toBeInTheDocument()
  })

  it('hides the write forms from a read-only role', async () => {
    renderProspect(makeUser(viewerPermissions))
    await screen.findByRole('heading', { level: 1, name: 'Alex Rivera' })
    expect(screen.queryByRole('form', { name: 'Log an activity' })).not.toBeInTheDocument()
    expect(screen.queryByRole('form', { name: 'Record consent' })).not.toBeInTheDocument()
    expect(screen.queryByRole('form', { name: 'Add a contact point' })).not.toBeInTheDocument()
    expect(screen.getByLabelText('Stage')).toBeDisabled()
  })

  it("says not found, without a retry, for a prospect outside the caller's scope", async () => {
    vi.mocked(api.prospect).mockRejectedValue(new ApiError(404, 'Not found'))
    renderProspect()
    expect(await screen.findByText('Prospect not found')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Try again' })).not.toBeInTheDocument()
  })

  it('shows a real error with a retry when the prospect cannot be loaded', async () => {
    vi.mocked(api.prospect).mockRejectedValue(new ApiError(500, 'boom'))
    renderProspect()
    expect(await screen.findByText('Could not load this prospect')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Try again' })).toBeInTheDocument()
  })
})
