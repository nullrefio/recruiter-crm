import { useState } from 'react'
import type { FormEvent } from 'react'
import { useAuth } from '../../auth/auth'
import { ConfirmDialog } from '../../components/ConfirmDialog'
import { Field } from '../../components/Field'
import { ErrorState, InlineError, LoadingState } from '../../components/States'
import type { Channel, ConsentMethod, ConsentModel, ContactPointModel } from '../../lib/api-types'
import { formatDateTime } from '../../lib/format'
import {
  channelLabels,
  channels,
  consentMethodLabels,
  consentMethods,
  consentStatusLabels,
} from '../../lib/labels'
import { useConsents, useRecordConsent, useWithdrawConsent } from '../../lib/queries'

const statusTone = {
  Granted: 'tone-success',
  Withdrawn: 'tone-muted',
  Pending: 'tone-warning',
  Unknown: 'tone-muted',
} as const

/** A text goes to a phone, an email to an email address; the form only offers matching pairs. */
function matches(point: ContactPointModel, channel: Channel): boolean {
  return channel === 'Sms' ? point.type === 'Phone' : point.type === 'Email'
}

export function ConsentPanel({
  prospectId,
  points,
}: {
  prospectId: string
  points: ContactPointModel[]
}) {
  const { can } = useAuth()
  const canManage = can('ManageConsent')
  const consents = useConsents(prospectId)
  const record = useRecordConsent(prospectId)
  const withdraw = useWithdrawConsent(prospectId)

  const [channel, setChannel] = useState<Channel>('Sms')
  const [method, setMethod] = useState<ConsentMethod>('Verbal')
  const [pointId, setPointId] = useState('')
  const [wording, setWording] = useState('')
  const [confirming, setConfirming] = useState<ConsentModel | null>(null)
  const [reason, setReason] = useState('')

  const eligible = points.filter((p) => p.isActive && matches(p, channel))
  const pointFor = (id: string) =>
    points.find((p) => p.contactPointId === id)?.value ?? 'a contact point'

  function submit(event: FormEvent) {
    event.preventDefault()
    record.mutate(
      {
        contactPointId: pointId,
        channel,
        method,
        wordingShown: wording.trim(),
      },
      { onSuccess: () => setWording('') },
    )
  }

  return (
    <section className="panel" aria-labelledby="consent-h">
      <h2 id="consent-h">Consent</h2>
      {consents.isLoading && <LoadingState />}
      {consents.isError && (
        <ErrorState error={consents.error} onRetry={() => void consents.refetch()} />
      )}
      {consents.data && consents.data.items.length === 0 && (
        <p>No consent is recorded. Without it no text or email can be sent to this prospect.</p>
      )}
      {consents.data && consents.data.items.length > 0 && (
        <ul className="plain-list">
          {consents.data.items.map((c) => (
            <li key={c.consentId}>
              <div className="row row-between">
                <div>
                  <span className={`badge ${statusTone[c.status]}`}>
                    {consentStatusLabels[c.status]}
                  </span>{' '}
                  <strong>{channelLabels[c.channel]}</strong> for {pointFor(c.contactPointId)}
                  <div>
                    <small>
                      {consentMethodLabels[c.method]}, {formatDateTime(c.consentTimestamp)}
                      {c.withdrawnTimestamp &&
                        `, withdrawn ${formatDateTime(c.withdrawnTimestamp)}`}
                      {c.withdrawnReason && ` (${c.withdrawnReason})`}
                    </small>
                  </div>
                  <details>
                    <summary>Wording shown</summary>
                    <p>{c.wordingShown}</p>
                  </details>
                </div>
                {canManage && c.status === 'Granted' && c.isActive && (
                  <button
                    type="button"
                    className="btn btn-small"
                    aria-label={`Withdraw ${channelLabels[c.channel]} consent for ${pointFor(c.contactPointId)}`}
                    onClick={() => {
                      setReason('')
                      setConfirming(c)
                    }}
                  >
                    Withdraw
                  </button>
                )}
              </div>
            </li>
          ))}
        </ul>
      )}

      {canManage && (
        <form className="stack" onSubmit={submit} aria-label="Record consent">
          <h3>Record consent</h3>
          <div className="row">
            <Field label="Channel">
              {(p) => (
                <select
                  {...p}
                  value={channel}
                  onChange={(e) => {
                    setChannel(e.target.value as Channel)
                    setPointId('')
                  }}
                >
                  {channels.map((c) => (
                    <option key={c} value={c}>
                      {channelLabels[c]}
                    </option>
                  ))}
                </select>
              )}
            </Field>
            <Field
              label="Contact point"
              hint={eligible.length === 0 ? 'Add a matching contact point first.' : undefined}
            >
              {(p) => (
                <select
                  {...p}
                  required
                  value={pointId}
                  onChange={(e) => setPointId(e.target.value)}
                >
                  <option value="">Choose</option>
                  {eligible.map((x) => (
                    <option key={x.contactPointId} value={x.contactPointId}>
                      {x.value}
                    </option>
                  ))}
                </select>
              )}
            </Field>
            <Field label="How they agreed">
              {(p) => (
                <select
                  {...p}
                  value={method}
                  onChange={(e) => setMethod(e.target.value as ConsentMethod)}
                >
                  {consentMethods.map((m) => (
                    <option key={m} value={m}>
                      {consentMethodLabels[m]}
                    </option>
                  ))}
                </select>
              )}
            </Field>
          </div>
          <Field label="Wording they saw or heard" hint="Recorded exactly as the proof of consent.">
            {(p) => (
              <textarea
                {...p}
                required
                value={wording}
                onChange={(e) => setWording(e.target.value)}
              />
            )}
          </Field>
          <InlineError error={record.error} />
          <button
            type="submit"
            className="btn"
            disabled={record.isPending || !pointId || !wording.trim()}
          >
            Record consent
          </button>
        </form>
      )}

      {confirming && (
        <ConfirmDialog
          title="Withdraw consent"
          danger
          confirmLabel="Withdraw consent"
          busy={withdraw.isPending}
          error={withdraw.error}
          consequence={
            <p>
              From now on no {channelLabels[confirming.channel].toLowerCase()} will be sent to{' '}
              <strong>{pointFor(confirming.contactPointId)}</strong>: the contact gate refuses it
              and any sequence step for it is skipped. To message them again you must record fresh
              consent.
            </p>
          }
          onCancel={() => setConfirming(null)}
          onConfirm={() =>
            withdraw.mutate(
              { consentId: confirming.consentId, reason: reason.trim() || undefined },
              { onSuccess: () => setConfirming(null) },
            )
          }
        >
          <Field label="Reason (optional)">
            {(p) => <input {...p} value={reason} onChange={(e) => setReason(e.target.value)} />}
          </Field>
        </ConfirmDialog>
      )}
    </section>
  )
}
