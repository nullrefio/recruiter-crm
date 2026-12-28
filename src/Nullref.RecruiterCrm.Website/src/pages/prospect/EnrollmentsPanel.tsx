import { useState } from 'react'
import { Link } from 'react-router-dom'
import { useAuth } from '../../auth/auth'
import { ConfirmDialog } from '../../components/ConfirmDialog'
import { StatusBadge } from '../../components/StatusBadge'
import { EmptyState, ErrorState, InlineError, LoadingState } from '../../components/States'
import type { EnrollmentModel } from '../../lib/api-types'
import { formatDateTime } from '../../lib/format'
import { useEnrollmentAction, useEnrollments } from '../../lib/queries'

export function EnrollmentsPanel({ prospectId }: { prospectId: string }) {
  const { can } = useAuth()
  const canEnrol = can('EnrollProspects')
  const list = useEnrollments({ prospectId, pageSize: 20 }, can('ViewSequences'))
  const pause = useEnrollmentAction('pause')
  const resume = useEnrollmentAction('resume')
  const remove = useEnrollmentAction('remove')
  const [removing, setRemoving] = useState<EnrollmentModel | null>(null)

  if (!can('ViewSequences')) return null

  return (
    <section className="panel" aria-labelledby="enr-h">
      <h2 id="enr-h">Sequences</h2>
      {list.isLoading && <LoadingState />}
      {list.isError && <ErrorState error={list.error} onRetry={() => void list.refetch()} />}
      {list.data && list.data.items.length === 0 && (
        <EmptyState title="Not in any sequence">
          Enrol this prospect from the <Link to={`/prospects`}>Prospects list</Link>.
        </EmptyState>
      )}
      {list.data && list.data.items.length > 0 && (
        <ul className="plain-list">
          {list.data.items.map((e) => {
            const live = e.status === 'Active' || e.status === 'Paused'
            return (
              <li key={e.enrollmentId} className="row row-between">
                <div>
                  <strong>{e.sequenceName}</strong>{' '}
                  <StatusBadge kind="enrollment" status={e.status} />
                  <div>
                    <small>
                      Step {Math.min(e.currentStepNumber, e.stepCount)} of {e.stepCount}
                      {e.nextSendTimestamp &&
                        live &&
                        `, next ${formatDateTime(e.nextSendTimestamp)}`}
                      {e.stoppedReason && `, ${e.stoppedReason}`}
                    </small>
                  </div>
                </div>
                {canEnrol && live && (
                  <div className="row">
                    {e.status === 'Active' ? (
                      <button
                        type="button"
                        className="btn btn-small"
                        disabled={pause.isPending}
                        aria-label={`Pause ${e.sequenceName}`}
                        onClick={() => pause.mutate(e.enrollmentId)}
                      >
                        Pause
                      </button>
                    ) : (
                      <button
                        type="button"
                        className="btn btn-small"
                        disabled={resume.isPending}
                        aria-label={`Resume ${e.sequenceName}`}
                        onClick={() => resume.mutate(e.enrollmentId)}
                      >
                        Resume
                      </button>
                    )}
                    <button
                      type="button"
                      className="btn btn-small"
                      aria-label={`Remove from ${e.sequenceName}`}
                      onClick={() => setRemoving(e)}
                    >
                      Remove
                    </button>
                  </div>
                )}
              </li>
            )
          })}
        </ul>
      )}
      <InlineError error={pause.error ?? resume.error} />
      {removing && (
        <ConfirmDialog
          title="Remove from sequence"
          danger
          confirmLabel="Remove from sequence"
          busy={remove.isPending}
          error={remove.error}
          consequence={
            <p>
              <strong>{removing.prospectName}</strong> leaves{' '}
              <strong>{removing.sequenceName}</strong> and none of its remaining steps will be sent.
              Messages already sent stay on the record. This cannot be undone; to start again you
              would enrol them afresh.
            </p>
          }
          onCancel={() => setRemoving(null)}
          onConfirm={() =>
            remove.mutate(removing.enrollmentId, { onSuccess: () => setRemoving(null) })
          }
        />
      )}
    </section>
  )
}
