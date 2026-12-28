import { useState } from 'react'
import { Link } from 'react-router-dom'
import { Field } from './Field'
import { InlineError } from './States'
import { useEnroll, useSequences } from '../lib/queries'
import { pluralise } from '../lib/format'
import type { EnrollmentResultModel } from '../lib/api-types'

/**
 * Enrol the selected prospects in a sequence. Enrolling sends nothing by itself: each step is
 * checked against the contact gate when it comes due, and a step that fails is recorded as skipped.
 */
export function EnrollBar({
  prospectIds,
  onDone,
}: {
  prospectIds: string[]
  /** Called with the outcome for each prospect. The caller shows it (see `EnrollmentResults`): this bar goes away once the selection is cleared. */
  onDone?: (results: EnrollmentResultModel[]) => void
}) {
  const sequences = useSequences({ isActive: true, pageSize: 100 })
  const [sequenceId, setSequenceId] = useState('')
  const enroll = useEnroll(sequenceId)

  const active = sequences.data?.items ?? []

  return (
    <div className="panel stack" aria-label="Enrol in a sequence">
      <div className="row">
        <Field label="Sequence" hint="Only sequences that are switched on are listed.">
          {(p) => (
            <select {...p} value={sequenceId} onChange={(e) => setSequenceId(e.target.value)}>
              <option value="">Choose a sequence</option>
              {active.map((s) => (
                <option key={s.sequenceId} value={s.sequenceId}>
                  {s.name} ({pluralise(s.stepCount, 'step')})
                </option>
              ))}
            </select>
          )}
        </Field>
        <button
          type="button"
          className="btn btn-primary"
          disabled={!sequenceId || prospectIds.length === 0 || enroll.isPending}
          onClick={() =>
            enroll.mutate(prospectIds, {
              onSuccess: (r) => onDone?.(r.items),
            })
          }
        >
          {enroll.isPending ? 'Enrolling...' : `Enrol ${pluralise(prospectIds.length, 'prospect')}`}
        </button>
      </div>
      {sequences.isError && <InlineError error={sequences.error} />}
      {sequences.data && active.length === 0 && (
        <p>
          No sequence is switched on. <Link to="/sequences">Open Sequences</Link> to create or
          switch one on.
        </p>
      )}
      <InlineError error={enroll.error} />
    </div>
  )
}

/** What happened to each prospect that was just enrolled, including why one was not. */
export function EnrollmentResults({
  results,
  onDismiss,
}: {
  results: EnrollmentResultModel[]
  onDismiss: () => void
}) {
  return (
    <div className="panel stack">
      <ul className="plain-list" aria-label="Enrolment results">
        {results.map((r) => (
          <li key={r.prospectId}>
            <span className={`badge ${r.enrolled ? 'tone-success' : 'tone-warning'}`}>
              {r.enrolled ? 'Enrolled' : 'Not enrolled'}
            </span>{' '}
            <Link to={`/prospects/${r.prospectId}`}>Prospect</Link>: {r.message}
          </li>
        ))}
      </ul>
      <div className="row">
        <button type="button" className="btn btn-small" onClick={onDismiss}>
          Dismiss
        </button>
      </div>
    </div>
  )
}
