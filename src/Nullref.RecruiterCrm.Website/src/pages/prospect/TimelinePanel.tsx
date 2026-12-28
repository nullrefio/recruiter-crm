import { useState } from 'react'
import type { FormEvent } from 'react'
import { useAuth } from '../../auth/auth'
import { Field } from '../../components/Field'
import { EmptyState, ErrorState, InlineError, LoadingState } from '../../components/States'
import type { ActivityType, Direction } from '../../lib/api-types'
import { formatDateTime } from '../../lib/format'
import { activityLabels, activityTypesLoggable, directionLabels } from '../../lib/labels'
import { useActivities, useLogActivity } from '../../lib/queries'

export function TimelinePanel({ prospectId }: { prospectId: string }) {
  const { can } = useAuth()
  const activities = useActivities(prospectId)
  const log = useLogActivity(prospectId)
  const [type, setType] = useState<ActivityType>('Note')
  const [direction, setDirection] = useState<Direction>('Outbound')
  const [subject, setSubject] = useState('')
  const [body, setBody] = useState('')

  function submit(event: FormEvent) {
    event.preventDefault()
    log.mutate(
      {
        type,
        direction: type === 'Note' ? 'Unknown' : direction,
        subject: subject.trim() || undefined,
        body: body.trim() || undefined,
      },
      {
        onSuccess: () => {
          setSubject('')
          setBody('')
        },
      },
    )
  }

  return (
    <section className="panel" aria-labelledby="timeline-h">
      <h2 id="timeline-h">Timeline</h2>
      {can('LogActivity') && (
        <form className="stack" onSubmit={submit} aria-label="Log an activity">
          <div className="row">
            <Field label="Log a">
              {(p) => (
                <select
                  {...p}
                  value={type}
                  onChange={(e) => setType(e.target.value as ActivityType)}
                >
                  {activityTypesLoggable.map((t) => (
                    <option key={t} value={t}>
                      {activityLabels[t]}
                    </option>
                  ))}
                </select>
              )}
            </Field>
            {type !== 'Note' && (
              <Field label="Direction">
                {(p) => (
                  <select
                    {...p}
                    value={direction}
                    onChange={(e) => setDirection(e.target.value as Direction)}
                  >
                    <option value="Outbound">Outbound</option>
                    <option value="Inbound">Inbound</option>
                  </select>
                )}
              </Field>
            )}
            <Field label="Subject">
              {(p) => <input {...p} value={subject} onChange={(e) => setSubject(e.target.value)} />}
            </Field>
          </div>
          <Field label="Details">
            {(p) => <textarea {...p} value={body} onChange={(e) => setBody(e.target.value)} />}
          </Field>
          <InlineError error={log.error} />
          <button
            type="submit"
            className="btn"
            disabled={log.isPending || (!subject.trim() && !body.trim())}
          >
            Add to timeline
          </button>
        </form>
      )}
      {activities.isLoading && <LoadingState label="Loading the timeline" />}
      {activities.isError && (
        <ErrorState error={activities.error} onRetry={() => void activities.refetch()} />
      )}
      {activities.data && activities.data.items.length === 0 && (
        <EmptyState title="Nothing logged yet">
          Messages, replies, calls and notes appear here, newest first.
        </EmptyState>
      )}
      {activities.data && activities.data.items.length > 0 && (
        <ul className="timeline">
          {activities.data.items.map((a) => (
            <li key={a.activityId}>
              <time dateTime={a.occurredTimestamp}>{formatDateTime(a.occurredTimestamp)}</time>
              <div>
                <strong>{activityLabels[a.type]}</strong>{' '}
                {a.direction !== 'Unknown' && <small>{directionLabels[a.direction]}</small>}
                {a.subject && <div>{a.subject}</div>}
                {a.body && <p className="body">{a.body}</p>}
                {a.outcome && <small>Outcome: {a.outcome}</small>}
                {a.loggedByName && <small> by {a.loggedByName}</small>}
              </div>
            </li>
          ))}
        </ul>
      )}
    </section>
  )
}
