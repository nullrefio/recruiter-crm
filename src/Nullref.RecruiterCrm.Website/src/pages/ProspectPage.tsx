import { Link, useParams } from 'react-router-dom'
import { PageHeader } from '../components/PageHeader'
import { StatusBadge } from '../components/StatusBadge'
import { ErrorState, LoadingState } from '../components/States'
import { ApiError } from '../lib/api'
import { formatDate } from '../lib/format'
import { useProspect } from '../lib/queries'
import { ConsentPanel } from './prospect/ConsentPanel'
import { ContactPointsPanel } from './prospect/ContactPointsPanel'
import { ContactabilityPanel } from './prospect/ContactabilityPanel'
import { EnrollmentsPanel } from './prospect/EnrollmentsPanel'
import { FollowUpsPanel } from './prospect/FollowUpsPanel'
import { HandoffPanel } from './prospect/HandoffPanel'
import { StagePanel } from './prospect/StagePanel'
import { TimelinePanel } from './prospect/TimelinePanel'

export default function ProspectPage() {
  const { prospectId = '' } = useParams()
  const prospect = useProspect(prospectId)

  if (prospect.isLoading) return <LoadingState label="Loading the prospect" />
  if (prospect.isError) {
    const missing = prospect.error instanceof ApiError && prospect.error.status === 404
    return (
      <ErrorState
        title={missing ? 'Prospect not found' : 'Could not load this prospect'}
        error={
          missing
            ? new Error('It does not exist, or it is outside the prospects you can see.')
            : prospect.error
        }
        onRetry={missing ? undefined : () => void prospect.refetch()}
      />
    )
  }
  const p = prospect.data
  if (!p) return null
  const points = p.contactPoints ?? []

  return (
    <>
      <p>
        <Link to="/prospects">Back to prospects</Link>
      </p>
      <PageHeader
        title={`${p.firstName} ${p.lastName}`}
        subtitle={
          <>
            <StatusBadge kind="stage" status={p.stage} />{' '}
            {[p.profession, p.specialty].filter(Boolean).join(', ')}
            {p.city || p.stateCode ? `. ${[p.city, p.stateCode].filter(Boolean).join(', ')}` : ''}
          </>
        }
      />
      <dl className="kv panel">
        <dt>Owner</dt>
        <dd>{p.ownerName}</dd>
        {p.npi && (
          <>
            <dt>NPI</dt>
            <dd className="mono">{p.npi}</dd>
          </>
        )}
        {p.timeZoneId && (
          <>
            <dt>Time zone</dt>
            <dd>{p.timeZoneId}</dd>
          </>
        )}
        {p.stageChangedTimestamp && (
          <>
            <dt>Stage changed</dt>
            <dd>{formatDate(p.stageChangedTimestamp)}</dd>
          </>
        )}
        {p.notes && (
          <>
            <dt>Notes</dt>
            <dd>{p.notes}</dd>
          </>
        )}
      </dl>
      <div className="grid grid-2" style={{ marginTop: '1rem' }}>
        <div className="stack">
          <ContactabilityPanel prospectId={p.prospectId} timeZoneId={p.timeZoneId} />
          <ContactPointsPanel prospectId={p.prospectId} points={points} />
          <ConsentPanel prospectId={p.prospectId} points={points} />
        </div>
        <div className="stack">
          <StagePanel prospect={p} />
          <EnrollmentsPanel prospectId={p.prospectId} />
          <HandoffPanel prospect={p} />
          <FollowUpsPanel prospectId={p.prospectId} />
        </div>
      </div>
      <div style={{ marginTop: '1rem' }}>
        <TimelinePanel prospectId={p.prospectId} />
      </div>
    </>
  )
}
