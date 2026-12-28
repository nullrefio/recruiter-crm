import { ErrorState, LoadingState } from '../../components/States'
import type { ContactDecisionModel } from '../../lib/api-types'
import { channelLabels, decisionReasonLabels } from '../../lib/labels'
import { describeQuietHours } from '../../lib/quietHours'
import { useContactability } from '../../lib/queries'

function Decision({ decision }: { decision: ContactDecisionModel }) {
  return (
    <div className="card">
      <h3>{channelLabels[decision.channel]}</h3>
      <p>
        <span className={`badge ${decision.allowed ? 'tone-success' : 'tone-warning'}`}>
          {decision.allowed ? 'Can contact' : 'Cannot contact'}
        </span>{' '}
        <small>{decisionReasonLabels[decision.reason]}</small>
      </p>
      <p>{decision.message}</p>
    </div>
  )
}

/**
 * What the single contact gate (`CanContact`) says right now for each channel, with its reason. The
 * gate runs again when a message is actually about to go out; this is the same answer, on demand.
 */
export function ContactabilityPanel({
  prospectId,
  timeZoneId,
}: {
  prospectId: string
  timeZoneId: string | null | undefined
}) {
  const result = useContactability(prospectId)
  const quiet = describeQuietHours(timeZoneId)

  return (
    <section className="panel" aria-labelledby="contactability-h">
      <h2 id="contactability-h">Can we contact them?</h2>
      {result.isLoading && <LoadingState />}
      {result.isError && <ErrorState error={result.error} onRetry={() => void result.refetch()} />}
      {result.data && (
        <div className="grid grid-2">
          <Decision decision={result.data.sms} />
          <Decision decision={result.data.email} />
        </div>
      )}
      <p className={quiet.quiet || !quiet.known ? 'inline-error' : undefined}>{quiet.text}</p>
    </section>
  )
}
