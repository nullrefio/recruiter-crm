import { useState } from 'react'
import type { FormEvent } from 'react'
import { useAuth } from '../../auth/auth'
import { Field } from '../../components/Field'
import { InlineError } from '../../components/States'
import type { ContactPointKind, ContactPointModel, ContactPointType } from '../../lib/api-types'
import { formatPhone } from '../../lib/format'
import { contactKindLabels, contactSourceLabels, contactTypeLabels } from '../../lib/labels'
import { useCreateContactPoint, useUpdateContactPoint } from '../../lib/queries'

function display(point: ContactPointModel): string {
  return point.type === 'Phone' ? formatPhone(point.value) : point.value
}

export function ContactPointsPanel({
  prospectId,
  points,
}: {
  prospectId: string
  points: ContactPointModel[]
}) {
  const { can } = useAuth()
  const canEdit = can('EditProspects')
  const create = useCreateContactPoint(prospectId)
  const update = useUpdateContactPoint(prospectId)
  const [type, setType] = useState<ContactPointType>('Email')
  const [kind, setKind] = useState<ContactPointKind>('Personal')
  const [value, setValue] = useState('')

  function add(event: FormEvent) {
    event.preventDefault()
    create.mutate(
      { type, kind, value: value.trim(), source: 'Entered', isPrimary: false },
      { onSuccess: () => setValue('') },
    )
  }

  return (
    <section className="panel" aria-labelledby="cp-h">
      <h2 id="cp-h">Contact points</h2>
      {points.length === 0 && (
        <p>
          No email or phone yet. Sourcing from the registry gives a practice line at most, never a
          personal address, so add one the prospect gave you.
        </p>
      )}
      {points.length > 0 && (
        <ul className="plain-list">
          {points.map((p) => (
            <li key={p.contactPointId} className="row row-between">
              <div>
                <strong>{display(p)}</strong>{' '}
                <small>
                  {contactTypeLabels[p.type]}, {contactKindLabels[p.kind]},{' '}
                  {contactSourceLabels[p.source]}
                </small>
                <div className="row">
                  {p.isPrimary && <span className="badge tone-info">Primary</span>}
                  {p.isVerified && <span className="badge tone-success">Verified</span>}
                  {!p.isActive && <span className="badge tone-muted">Inactive</span>}
                  {p.isSuppressed && <span className="badge tone-danger">Suppressed</span>}
                  {p.kind === 'Practice' && p.type === 'Phone' && (
                    <span className="badge tone-warning">Never texted</span>
                  )}
                </div>
              </div>
              {canEdit && (
                <button
                  type="button"
                  className="btn btn-small"
                  disabled={update.isPending}
                  aria-label={`${p.isActive ? 'Deactivate' : 'Reactivate'} ${display(p)}`}
                  onClick={() =>
                    update.mutate({
                      contactPointId: p.contactPointId,
                      model: {
                        kind: p.kind,
                        isPrimary: p.isPrimary,
                        isVerified: p.isVerified,
                        isActive: !p.isActive,
                      },
                    })
                  }
                >
                  {p.isActive ? 'Deactivate' : 'Reactivate'}
                </button>
              )}
            </li>
          ))}
        </ul>
      )}
      <InlineError error={update.error} />
      {canEdit && (
        <form className="row" onSubmit={add} aria-label="Add a contact point">
          <Field label="Type">
            {(p) => (
              <select
                {...p}
                value={type}
                onChange={(e) => setType(e.target.value as ContactPointType)}
              >
                <option value="Email">Email</option>
                <option value="Phone">Phone</option>
              </select>
            )}
          </Field>
          <Field label="Kind">
            {(p) => (
              <select
                {...p}
                value={kind}
                onChange={(e) => setKind(e.target.value as ContactPointKind)}
              >
                <option value="Personal">Personal</option>
                <option value="Practice">Practice line</option>
              </select>
            )}
          </Field>
          <Field label={type === 'Email' ? 'Email address' : 'Phone number'}>
            {(p) => (
              <input {...p} required value={value} onChange={(e) => setValue(e.target.value)} />
            )}
          </Field>
          <button type="submit" className="btn" disabled={create.isPending || !value.trim()}>
            Add
          </button>
        </form>
      )}
      <InlineError error={create.error} />
    </section>
  )
}
