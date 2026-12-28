import { useState } from 'react'
import type { FormEvent } from 'react'
import { useAuth } from '../../auth/auth'
import { Field } from '../../components/Field'
import { ErrorState, InlineError, LoadingState } from '../../components/States'
import { formatDateTime } from '../../lib/format'
import { useCompleteFollowUp, useCreateFollowUp, useFollowUps } from '../../lib/queries'

function tomorrowAt9(): string {
  const d = new Date()
  d.setDate(d.getDate() + 1)
  const pad = (n: number) => String(n).padStart(2, '0')
  return `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}T09:00`
}

export function FollowUpsPanel({ prospectId }: { prospectId: string }) {
  const { can } = useAuth()
  const canManage = can('ManageFollowUps')
  const list = useFollowUps({ prospectId, view: 'Open', pageSize: 20 })
  const create = useCreateFollowUp(prospectId)
  const complete = useCompleteFollowUp()
  const [title, setTitle] = useState('')
  const [due, setDue] = useState(tomorrowAt9)

  function submit(event: FormEvent) {
    event.preventDefault()
    create.mutate(
      { title: title.trim(), dueTimestamp: `${due}:00` },
      { onSuccess: () => setTitle('') },
    )
  }

  return (
    <section className="panel" aria-labelledby="fu-h">
      <h2 id="fu-h">Follow-ups</h2>
      {list.isLoading && <LoadingState />}
      {list.isError && <ErrorState error={list.error} onRetry={() => void list.refetch()} />}
      {list.data && list.data.items.length === 0 && <p>No open follow-ups.</p>}
      {list.data && list.data.items.length > 0 && (
        <ul className="plain-list">
          {list.data.items.map((t) => (
            <li key={t.followUpTaskId} className="row row-between">
              <div>
                <strong>{t.title}</strong>
                <div>
                  <small>
                    due {formatDateTime(t.dueTimestamp)}, {t.assignedUserName}
                  </small>
                </div>
              </div>
              <button
                type="button"
                className="btn btn-small"
                disabled={!canManage || complete.isPending}
                aria-label={`Mark done: ${t.title}`}
                onClick={() => complete.mutate(t.followUpTaskId)}
              >
                Mark done
              </button>
            </li>
          ))}
        </ul>
      )}
      <InlineError error={complete.error} />
      {canManage && (
        <form className="row" onSubmit={submit} aria-label="Add a follow-up">
          <Field label="Follow-up">
            {(p) => (
              <input {...p} required value={title} onChange={(e) => setTitle(e.target.value)} />
            )}
          </Field>
          <Field label="Due">
            {(p) => (
              <input
                {...p}
                type="datetime-local"
                required
                value={due}
                onChange={(e) => setDue(e.target.value)}
              />
            )}
          </Field>
          <button
            type="submit"
            className="btn"
            disabled={create.isPending || !title.trim() || !due}
          >
            Add follow-up
          </button>
        </form>
      )}
      <InlineError error={create.error} />
    </section>
  )
}
