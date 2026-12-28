import { useState } from 'react'
import { useAuth } from '../../auth/auth'
import { ConfirmDialog } from '../../components/ConfirmDialog'
import { StatusBadge } from '../../components/StatusBadge'
import { ErrorState, InlineError, LoadingState } from '../../components/States'
import type { ProspectModel } from '../../lib/api-types'
import { formatDateTime } from '../../lib/format'
import { handoffBlocker } from '../../lib/prospectRules'
import { useHandOff, useHandoff, useRetryHandoff } from '../../lib/queries'

export function HandoffPanel({ prospect }: { prospect: ProspectModel }) {
  const { can } = useAuth()
  const id = prospect.prospectId
  const handoff = useHandoff(id)
  const handOff = useHandOff(id)
  const retry = useRetryHandoff(id)
  const [confirming, setConfirming] = useState(false)
  const canHandOff = can('HandOffProspects')
  const blocker = handoffBlocker(prospect)

  return (
    <section className="panel" aria-labelledby="handoff-h">
      <h2 id="handoff-h">Hand-off to HireHub</h2>
      {handoff.isLoading && <LoadingState />}
      {handoff.isError && (
        <ErrorState error={handoff.error} onRetry={() => void handoff.refetch()} />
      )}
      {handoff.data === null && (
        <>
          <p>
            Not handed off. When this prospect is interested, hand them to HireHub as a candidate.
          </p>
          {blocker && <p className="field-hint">{blocker}</p>}
          {canHandOff ? (
            <button
              type="button"
              className="btn btn-primary"
              disabled={blocker !== null}
              onClick={() => setConfirming(true)}
            >
              Hand off to HireHub
            </button>
          ) : (
            <p className="field-hint">Your role cannot hand off prospects.</p>
          )}
        </>
      )}
      {handoff.data && (
        <>
          <dl className="kv">
            <dt>Status</dt>
            <dd>
              <StatusBadge kind="handoff" status={handoff.data.syncStatus} />
            </dd>
            <dt>Handed off</dt>
            <dd>{formatDateTime(handoff.data.handedOffTimestamp)}</dd>
            <dt>Attempts</dt>
            <dd>{handoff.data.syncAttemptCount}</dd>
            {handoff.data.syncedTimestamp && (
              <>
                <dt>Synced</dt>
                <dd>{formatDateTime(handoff.data.syncedTimestamp)}</dd>
              </>
            )}
            {handoff.data.hirehubCandidateId && (
              <>
                <dt>HireHub candidate</dt>
                <dd className="mono">{handoff.data.hirehubCandidateId}</dd>
              </>
            )}
          </dl>
          {handoff.data.syncStatus === 'Queued' && (
            <p className="field-hint">
              Queued: the background push sends it to HireHub. Nothing has reached HireHub yet.
            </p>
          )}
          {handoff.data.lastError && (
            <p className="inline-error" role="alert">
              Last error: {handoff.data.lastError}
            </p>
          )}
          {handoff.data.syncStatus === 'Failed' && canHandOff && (
            <button
              type="button"
              className="btn"
              disabled={retry.isPending}
              onClick={() => retry.mutate()}
            >
              {retry.isPending ? 'Retrying...' : 'Retry the push'}
            </button>
          )}
          <InlineError error={retry.error} />
        </>
      )}
      {confirming && (
        <ConfirmDialog
          title="Hand off to HireHub"
          confirmLabel="Hand off"
          busy={handOff.isPending}
          error={handOff.error}
          consequence={
            <>
              <p>
                <strong>
                  {prospect.firstName} {prospect.lastName}
                </strong>{' '}
                will be sent to HireHub as a candidate with only their name, personal email and
                phone.
              </p>
              <ul>
                <li>Their stage becomes Handed off, and it can no longer be changed by hand.</li>
                <li>
                  Every sequence they are in ends. Nothing further is sent from Recruiter CRM.
                </li>
                <li>
                  The push is queued and runs in the background; this does not message the prospect.
                </li>
              </ul>
            </>
          }
          onCancel={() => setConfirming(false)}
          onConfirm={() => handOff.mutate(undefined, { onSuccess: () => setConfirming(false) })}
        />
      )}
    </section>
  )
}
