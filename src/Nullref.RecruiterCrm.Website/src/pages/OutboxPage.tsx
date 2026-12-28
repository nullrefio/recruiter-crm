import { useState } from 'react'
import { Link } from 'react-router-dom'
import { Field } from '../components/Field'
import { PageHeader } from '../components/PageHeader'
import { Pager } from '../components/Pager'
import { StatusBadge } from '../components/StatusBadge'
import { EmptyState, ErrorState, LoadingState, Notice } from '../components/States'
import type { Channel, Direction, MessageModel, MessageStatus } from '../lib/api-types'
import { formatDateTime } from '../lib/format'
import { isLogOnly } from '../lib/outbox'
import { channelLabels, channels, directionLabels, messageStatusLabels } from '../lib/labels'
import { useMessagingStatus, useMessages } from '../lib/queries'

const statuses: MessageStatus[] = ['Queued', 'Sent', 'Delivered', 'Failed', 'Received', 'Blocked']
const directions: Direction[] = ['Outbound', 'Inbound']
const PAGE_SIZE = 25

function ProviderCell({ message }: { message: MessageModel }) {
  if (message.direction === 'Inbound') return <>{message.providerName ?? 'Provider'}</>
  if (message.status === 'Blocked') return <small>Not sent: refused by the contact gate</small>
  return isLogOnly(message.providerName) ? (
    <span className="badge tone-info" title="Written to the log only. Nothing left this system.">
      LogOnly (not sent)
    </span>
  ) : (
    <span className="badge tone-warning" title="Handed to a real provider.">
      {message.providerName} (real provider)
    </span>
  )
}

export default function OutboxPage() {
  const [channel, setChannel] = useState<Channel | ''>('')
  const [status, setStatus] = useState<MessageStatus | ''>('')
  const [direction, setDirection] = useState<Direction | ''>('')
  const [page, setPage] = useState(1)
  const [open, setOpen] = useState<string | null>(null)
  const system = useMessagingStatus()
  const list = useMessages({
    pageNumber: page,
    pageSize: PAGE_SIZE,
    channelFilter: channel ? [channel] : undefined,
    statusFilter: status ? [status] : undefined,
    directionFilter: direction ? [direction] : undefined,
  })

  const live = system.data ? system.data.smsEnabled || system.data.emailEnabled : null

  return (
    <>
      <PageHeader
        title="Outbox"
        subtitle="Every message the system composed or received. With the log-only sender, this is what would have gone out."
      />
      {system.data && (
        <Notice tone={live ? 'warning' : 'info'}>
          {live
            ? `Real sending is on for ${[system.data.smsEnabled && `text (${system.data.smsProvider})`, system.data.emailEnabled && `email (${system.data.emailProvider})`].filter(Boolean).join(' and ')}. Rows below with a real provider were handed to it.`
            : 'The log-only sender is active, so every outbound message here was recorded and nothing was sent. Real sending is a server setting, shown under Admin.'}
        </Notice>
      )}
      <div
        className="panel row"
        role="group"
        aria-label="Filter messages"
        style={{ marginTop: '1rem' }}
      >
        <Field label="Channel">
          {(p) => (
            <select
              {...p}
              value={channel}
              onChange={(e) => {
                setChannel(e.target.value as Channel | '')
                setPage(1)
              }}
            >
              <option value="">All</option>
              {channels.map((c) => (
                <option key={c} value={c}>
                  {channelLabels[c]}
                </option>
              ))}
            </select>
          )}
        </Field>
        <Field label="Status">
          {(p) => (
            <select
              {...p}
              value={status}
              onChange={(e) => {
                setStatus(e.target.value as MessageStatus | '')
                setPage(1)
              }}
            >
              <option value="">All</option>
              {statuses.map((s) => (
                <option key={s} value={s}>
                  {messageStatusLabels[s]}
                </option>
              ))}
            </select>
          )}
        </Field>
        <Field label="Direction">
          {(p) => (
            <select
              {...p}
              value={direction}
              onChange={(e) => {
                setDirection(e.target.value as Direction | '')
                setPage(1)
              }}
            >
              <option value="">All</option>
              {directions.map((d) => (
                <option key={d} value={d}>
                  {directionLabels[d]}
                </option>
              ))}
            </select>
          )}
        </Field>
      </div>

      <div className="stack" style={{ marginTop: '1rem' }}>
        {list.isLoading && <LoadingState label="Loading messages" />}
        {list.isError && <ErrorState error={list.error} onRetry={() => void list.refetch()} />}
        {list.data && list.data.items.length === 0 && (
          <EmptyState title="No messages">
            {channel || status || direction
              ? 'None match these filters.'
              : 'Nothing has been composed or received yet. Enrol a prospect in a sequence and let a step come due.'}
          </EmptyState>
        )}
        {list.data && list.data.items.length > 0 && (
          <>
            <div className="table-wrap">
              <table>
                <caption className="sr-only">Messages</caption>
                <thead>
                  <tr>
                    <th scope="col">When</th>
                    <th scope="col">Prospect</th>
                    <th scope="col">Channel</th>
                    <th scope="col">Direction</th>
                    <th scope="col">Status</th>
                    <th scope="col">Sent by</th>
                    <th scope="col">Message</th>
                  </tr>
                </thead>
                <tbody>
                  {list.data.items.map((m) => (
                    <tr key={m.messageId}>
                      <td>
                        {formatDateTime(
                          m.sentTimestamp ?? m.receivedTimestamp ?? m.createdTimestamp,
                        )}
                      </td>
                      <td>
                        <Link to={`/prospects/${m.prospectId}`}>{m.prospectName}</Link>
                      </td>
                      <td>{channelLabels[m.channel]}</td>
                      <td>{directionLabels[m.direction]}</td>
                      <td>
                        <StatusBadge kind="message" status={m.status} />
                        {m.errorMessage && (
                          <div>
                            <small>{m.errorMessage}</small>
                          </div>
                        )}
                      </td>
                      <td>
                        <ProviderCell message={m} />
                      </td>
                      <td>
                        <button
                          type="button"
                          className="btn btn-small"
                          aria-expanded={open === m.messageId}
                          onClick={() => setOpen(open === m.messageId ? null : m.messageId)}
                        >
                          {open === m.messageId ? 'Hide' : 'Show'}
                        </button>
                        {open === m.messageId && (
                          <div className="preview" style={{ marginTop: '0.4rem' }}>
                            <div>
                              <small>
                                From {m.fromAddress} to {m.toAddress}
                              </small>
                            </div>
                            {m.subject && (
                              <div>
                                <strong>{m.subject}</strong>
                              </div>
                            )}
                            {m.body}
                          </div>
                        )}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
            <Pager
              pageNumber={list.data.pageNumber}
              totalPages={list.data.totalPages}
              totalItems={list.data.totalItems}
              onPage={setPage}
            />
          </>
        )}
      </div>
    </>
  )
}
