import { screen } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError } from '../lib/api'
import type { MessageModel, MessagingStatusModel } from '../lib/api-types'
import { renderApp } from '../test/render'
import OutboxPage from './OutboxPage'

vi.mock('../lib/api', async (importOriginal) => {
  const actual = await importOriginal<typeof import('../lib/api')>()
  return { ...actual, api: { messages: vi.fn(), messagingStatus: vi.fn() } }
})
import { api } from '../lib/api'

const status = (over: Partial<MessagingStatusModel> = {}): MessagingStatusModel => ({
  smsEnabled: false,
  emailEnabled: false,
  smsProvider: 'LogOnly',
  emailProvider: 'LogOnly',
  smsProviderConfigured: false,
  emailProviderConfigured: false,
  unsubscribeConfigured: false,
  postalAddressConfigured: false,
  notice: '',
  ...over,
})
const message = (over: Partial<MessageModel>): MessageModel => ({
  messageId: 'm1',
  prospectId: 'p1',
  prospectName: 'Alex Rivera',
  channel: 'Sms',
  direction: 'Outbound',
  status: 'Sent',
  fromAddress: '+14045550100',
  toAddress: '+14045550142',
  body: 'Hi Alex',
  providerName: 'LogOnly',
  createdTimestamp: '2026-10-24T10:00:00',
  sentTimestamp: '2026-10-24T10:00:01',
  ...over,
})
const page = (items: MessageModel[]) => ({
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

beforeEach(() => {
  vi.mocked(api.messagingStatus).mockResolvedValue(status())
})

describe('OutboxPage', () => {
  it('marks a LogOnly message as not sent and explains the log-only sender', async () => {
    vi.mocked(api.messages).mockResolvedValue(page([message({})]))
    renderApp(<OutboxPage />)
    expect(await screen.findByText('LogOnly (not sent)')).toBeInTheDocument()
    expect(await screen.findByText(/log-only sender is active/i)).toBeInTheDocument()
  })

  it('distinguishes a message handed to a real provider', async () => {
    vi.mocked(api.messagingStatus).mockResolvedValue(
      status({ smsEnabled: true, smsProvider: 'Twilio' }),
    )
    vi.mocked(api.messages).mockResolvedValue(page([message({ providerName: 'Twilio' })]))
    renderApp(<OutboxPage />)
    expect(await screen.findByText('Twilio (real provider)')).toBeInTheDocument()
    expect(await screen.findByText(/Real sending is on for text \(Twilio\)/)).toBeInTheDocument()
  })

  it('says a blocked message was refused by the gate, not sent', async () => {
    vi.mocked(api.messages).mockResolvedValue(
      page([message({ status: 'Blocked', providerName: null })]),
    )
    renderApp(<OutboxPage />)
    expect(await screen.findByText(/refused by the contact gate/)).toBeInTheDocument()
    expect(screen.getByRole('cell', { name: 'Blocked' })).toBeInTheDocument()
  })

  it('shows an inbound reply as received', async () => {
    vi.mocked(api.messages).mockResolvedValue(
      page([message({ direction: 'Inbound', status: 'Received', providerName: 'Twilio' })]),
    )
    renderApp(<OutboxPage />)
    expect(await screen.findByText('Received')).toBeInTheDocument()
  })

  it('shows an empty state when there are no messages', async () => {
    vi.mocked(api.messages).mockResolvedValue(page([]))
    renderApp(<OutboxPage />)
    expect(await screen.findByText('No messages')).toBeInTheDocument()
  })

  it('shows the real error when the outbox cannot be loaded', async () => {
    vi.mocked(api.messages).mockRejectedValue(new ApiError(403, 'Forbidden'))
    renderApp(<OutboxPage />)
    expect(await screen.findByRole('alert')).toHaveTextContent('Your role does not allow this.')
  })
})
