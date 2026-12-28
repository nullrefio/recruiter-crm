import { Link } from 'react-router-dom'
import { useAuth } from '../auth/auth'
import { PageHeader } from '../components/PageHeader'
import { StatusBadge } from '../components/StatusBadge'
import { EmptyState, ErrorState, InlineError, LoadingState } from '../components/States'
import type { FollowUpTaskModel, FollowUpTaskView } from '../lib/api-types'
import { formatDateTime } from '../lib/format'
import { channelLabels } from '../lib/labels'
import { useCompleteFollowUp, useFollowUpSummary, useFollowUps, useMessages } from '../lib/queries'

function FollowUpList({ view, title }: { view: FollowUpTaskView; title: string }) {
  const { can } = useAuth()
  const list = useFollowUps({ view, pageSize: 20 })
  const complete = useCompleteFollowUp()
  const canManage = can('ManageFollowUps')

  return (
    <section className="panel" aria-labelledby={`fu-${view}`}>
      <h2 id={`fu-${view}`}>{title}</h2>
      {list.isLoading && <LoadingState />}
      {list.isError && <ErrorState error={list.error} onRetry={() => void list.refetch()} />}
      {list.data && list.data.items.length === 0 && <EmptyState title="Nothing here" />}
      {list.data && list.data.items.length > 0 && (
        <ul className="plain-list">
          {list.data.items.map((task: FollowUpTaskModel) => (
            <li key={task.followUpTaskId} className="row row-between">
              <div>
                <strong>{task.title}</strong>
                <div>
                  <Link to={`/prospects/${task.prospectId}`}>{task.prospectName}</Link>{' '}
                  <small>
                    due {formatDateTime(task.dueTimestamp)}, assigned to {task.assignedUserName}
                  </small>
                </div>
              </div>
              <button
                type="button"
                className="btn btn-small"
                disabled={!canManage || complete.isPending}
                title={canManage ? undefined : 'Your role cannot complete follow-ups'}
                aria-label={`Mark done: ${task.title}`}
                onClick={() => complete.mutate(task.followUpTaskId)}
              >
                Mark done
              </button>
            </li>
          ))}
        </ul>
      )}
      <InlineError error={complete.error} />
    </section>
  )
}

function NewReplies() {
  const { can } = useAuth()
  const allowed = can('ViewOutbox')
  const replies = useMessages({ directionFilter: ['Inbound'], pageSize: 8 }, allowed)

  return (
    <section className="panel" aria-labelledby="new-replies">
      <h2 id="new-replies">New replies</h2>
      {!allowed && (
        <EmptyState title="Replies are in the outbox">
          Your role cannot open the outbox. A reply also stops that prospect&apos;s sequence and
          creates a follow-up, which appears above.
        </EmptyState>
      )}
      {allowed && replies.isLoading && <LoadingState />}
      {allowed && replies.isError && (
        <ErrorState error={replies.error} onRetry={() => void replies.refetch()} />
      )}
      {replies.data && replies.data.items.length === 0 && (
        <EmptyState title="No replies yet">
          Replies from prospects show up here when they arrive.
        </EmptyState>
      )}
      {replies.data && replies.data.items.length > 0 && (
        <ul className="plain-list">
          {replies.data.items.map((m) => (
            <li key={m.messageId}>
              <div className="row row-between">
                <Link to={`/prospects/${m.prospectId}`}>{m.prospectName}</Link>
                <small>
                  {channelLabels[m.channel]},{' '}
                  {formatDateTime(m.receivedTimestamp ?? m.createdTimestamp)}
                </small>
              </div>
              <div>{m.body.length > 160 ? `${m.body.slice(0, 160)}...` : m.body}</div>
              <StatusBadge kind="message" status={m.status} />
            </li>
          ))}
        </ul>
      )}
    </section>
  )
}

export default function TodayPage() {
  const summary = useFollowUpSummary()

  return (
    <>
      <PageHeader
        title="Today"
        subtitle="What needs your attention: follow-ups that are due or late, and new replies."
      />
      {summary.isError && (
        <ErrorState error={summary.error} onRetry={() => void summary.refetch()} />
      )}
      {summary.data && (
        <div className="tiles" aria-label="Follow-up summary">
          <div className="tile">
            <strong>{summary.data.overdue}</strong>Overdue
          </div>
          <div className="tile">
            <strong>{summary.data.dueToday}</strong>Due today
          </div>
          <div className="tile">
            <strong>{summary.data.open}</strong>Open in all
          </div>
        </div>
      )}
      <div className="grid grid-2">
        <div className="stack">
          <FollowUpList view="Overdue" title="Overdue follow-ups" />
          <FollowUpList view="DueToday" title="Due today" />
        </div>
        <NewReplies />
      </div>
    </>
  )
}
