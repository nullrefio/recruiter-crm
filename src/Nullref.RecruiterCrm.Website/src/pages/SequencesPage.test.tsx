import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import type { EnrollmentModel, SequenceModel } from '../lib/api-types'
import { adminPermissions, makeUser, renderApp, viewerPermissions } from '../test/render'
import SequencesPage from './SequencesPage'

vi.mock('../lib/api', async (importOriginal) => {
  const actual = await importOriginal<typeof import('../lib/api')>()
  return {
    ...actual,
    api: {
      sequences: vi.fn(),
      sequence: vi.fn(),
      templates: vi.fn(),
      enrollments: vi.fn(),
      pauseEnrollment: vi.fn(),
      resumeEnrollment: vi.fn(),
      removeEnrollment: vi.fn(),
      replaceSteps: vi.fn(),
      prospects: vi.fn(),
      enroll: vi.fn(),
    },
  }
})
import { api } from '../lib/api'

const page = <T,>(items: T[]) => ({
  items,
  totalItems: items.length,
  pageNumber: 1,
  pageSize: 100,
  totalPages: 1,
  sortableFields: [],
  noCount: false,
  noCountLookAhead: 0,
  isLastPage: true,
})
const sequence = (over: Partial<SequenceModel> = {}): SequenceModel => ({
  sequenceId: 'q1',
  name: 'Locum outreach',
  ownerUserId: 'u1',
  ownerName: 'Jordan Lee',
  isActive: true,
  stepCount: 2,
  liveEnrollmentCount: 1,
  createdTimestamp: '2026-09-01T09:00:00',
  canEditSteps: true,
  steps: [
    {
      sequenceStepId: 's1',
      stepNumber: 1,
      channel: 'Sms',
      messageTemplateId: 't1',
      messageTemplateName: 'Intro text',
      delayHours: 0,
      sendWindowStartHour: 9,
      sendWindowEndHour: 17,
    },
    {
      sequenceStepId: 's2',
      stepNumber: 2,
      channel: 'Email',
      messageTemplateId: 't2',
      messageTemplateName: 'Follow-up email',
      delayHours: 72,
      sendWindowStartHour: 8,
      sendWindowEndHour: 12,
    },
  ],
  ...over,
})
const enrollment = (over: Partial<EnrollmentModel> = {}): EnrollmentModel => ({
  enrollmentId: 'e1',
  prospectId: 'p1',
  prospectName: 'Alex Rivera',
  sequenceId: 'q1',
  sequenceName: 'Locum outreach',
  status: 'Active',
  currentStepNumber: 1,
  stepCount: 2,
  nextSendTimestamp: '2026-10-25T09:00:00',
  enrolledTimestamp: '2026-10-20T09:00:00',
  ...over,
})
const admin = makeUser([...adminPermissions, 'ViewSequences'], { role: 'Admin' })

beforeEach(() => {
  vi.mocked(api.sequences).mockResolvedValue(page([{ ...sequence(), steps: undefined } as never]))
  vi.mocked(api.sequence).mockResolvedValue(sequence())
  vi.mocked(api.templates).mockResolvedValue(
    page([
      {
        messageTemplateId: 't1',
        name: 'Intro text',
        channel: 'Sms',
        isActive: true,
        createdTimestamp: '2026-09-01T09:00:00',
      },
      {
        messageTemplateId: 't2',
        name: 'Follow-up email',
        channel: 'Email',
        isActive: true,
        createdTimestamp: '2026-09-01T09:00:00',
      },
    ]),
  )
  vi.mocked(api.enrollments).mockResolvedValue(page([enrollment()]))
  vi.mocked(api.prospects).mockResolvedValue(page([]))
})

async function openSequence() {
  await userEvent.click(await screen.findByRole('button', { name: 'Locum outreach' }))
}

describe('SequencesPage', () => {
  it('lists sequences and invites a pick', async () => {
    renderApp(<SequencesPage />, { user: admin })
    expect(await screen.findByRole('button', { name: 'Locum outreach' })).toBeInTheDocument()
    expect(screen.getByText('Choose a sequence')).toBeInTheDocument()
  })

  it('shows editable steps with template, delay and send window', async () => {
    renderApp(<SequencesPage />, { user: admin })
    await openSequence()
    const steps = await screen.findByRole('list', { name: 'Steps' })
    expect(within(steps).getAllByRole('group')).toHaveLength(2)
    expect(within(steps).getByDisplayValue('72')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Save steps' })).toBeEnabled()
  })

  it('freezes the steps of a sequence that has been used, and says why', async () => {
    vi.mocked(api.sequence).mockResolvedValue(sequence({ canEditSteps: false }))
    renderApp(<SequencesPage />, { user: admin })
    await openSequence()
    expect(await screen.findByText(/steps are frozen/)).toBeInTheDocument()
    expect(screen.getByText(/Intro text/)).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Save steps' })).not.toBeInTheDocument()
  })

  it('blocks saving steps with a window that ends before it starts', async () => {
    renderApp(<SequencesPage />, { user: admin })
    await openSequence()
    const until = (await screen.findAllByLabelText('Send until (hour)'))[0]
    await userEvent.clear(until)
    await userEvent.type(until, '5')
    expect(screen.getByText(/window must end after it starts/)).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Save steps' })).toBeDisabled()
  })

  it('pauses an enrolment', async () => {
    vi.mocked(api.pauseEnrollment).mockResolvedValue(enrollment({ status: 'Paused' }))
    renderApp(<SequencesPage />, { user: admin })
    await openSequence()
    await userEvent.click(await screen.findByRole('button', { name: 'Pause Alex Rivera' }))
    expect(api.pauseEnrollment).toHaveBeenCalledWith('e1')
  })

  it('confirms before removing a prospect from the sequence and states the consequence', async () => {
    vi.mocked(api.removeEnrollment).mockResolvedValue(enrollment({ status: 'Completed' }))
    renderApp(<SequencesPage />, { user: admin })
    await openSequence()
    await userEvent.click(await screen.findByRole('button', { name: 'Remove Alex Rivera' }))
    const dialog = screen.getByRole('dialog', { name: 'Remove from sequence' })
    expect(dialog).toHaveTextContent('none of its remaining steps will be sent')
    expect(dialog).toHaveTextContent('cannot be undone')
    expect(api.removeEnrollment).not.toHaveBeenCalled()
    await userEvent.click(within(dialog).getByRole('button', { name: 'Remove from sequence' }))
    expect(api.removeEnrollment).toHaveBeenCalledWith('e1')
  })

  it('shows a resume button for a paused enrolment', async () => {
    vi.mocked(api.enrollments).mockResolvedValue(page([enrollment({ status: 'Paused' })]))
    renderApp(<SequencesPage />, { user: admin })
    await openSequence()
    expect(await screen.findByRole('button', { name: 'Resume Alex Rivera' })).toBeInTheDocument()
  })

  it('gives a read-only view to a role that can see sequences but not manage or enrol', async () => {
    renderApp(<SequencesPage />, { user: makeUser([...viewerPermissions, 'ViewSequences']) })
    await openSequence()
    await screen.findByText('Prospects in this sequence')
    expect(screen.queryByRole('button', { name: 'New sequence' })).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Save steps' })).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Pause Alex Rivera' })).not.toBeInTheDocument()
    expect(screen.queryByText('Enrol prospects')).not.toBeInTheDocument()
  })
})
