import { useState } from 'react'
import type { FormEvent } from 'react'
import { Link } from 'react-router-dom'
import { useAuth } from '../auth/auth'
import { ConfirmDialog } from '../components/ConfirmDialog'
import { Field } from '../components/Field'
import { PageHeader } from '../components/PageHeader'
import { ProspectPicker } from '../components/ProspectPicker'
import { StatusBadge } from '../components/StatusBadge'
import { EmptyState, ErrorState, InlineError, LoadingState } from '../components/States'
import type {
  EnrollmentModel,
  EnrollmentResultModel,
  SequenceModel,
  WriteSequenceStepModel,
} from '../lib/api-types'
import { formatDateTime, formatDelay, pluralise } from '../lib/format'
import { channelLabels, channels } from '../lib/labels'
import { formatSendWindow } from '../lib/quietHours'
import { MAX_STEPS, moveStep, newStep, stepsProblem, toWriteSteps } from '../lib/sequenceSteps'
import {
  useCreateSequence,
  useEnroll,
  useEnrollmentAction,
  useEnrollments,
  useReplaceSteps,
  useSequence,
  useSequences,
  useTemplates,
  useUpdateSequence,
} from '../lib/queries'
import type { Channel } from '../lib/api-types'

function StepsEditor({
  steps,
  onChange,
  disabled,
}: {
  steps: WriteSequenceStepModel[]
  onChange: (steps: WriteSequenceStepModel[]) => void
  disabled: boolean
}) {
  const templates = useTemplates({ isActive: true, pageSize: 100 })
  const items = templates.data?.items ?? []
  const patch = (i: number, change: Partial<WriteSequenceStepModel>) =>
    onChange(steps.map((s, idx) => (idx === i ? { ...s, ...change } : s)))

  return (
    <div className="stack">
      {templates.isError && (
        <ErrorState error={templates.error} onRetry={() => void templates.refetch()} />
      )}
      {steps.length === 0 && (
        <EmptyState title="No steps yet">Add the first message of the sequence.</EmptyState>
      )}
      <ol className="plain-list" aria-label="Steps">
        {steps.map((step, i) => {
          const options = items.filter((t) => t.channel === step.channel)
          return (
            <li key={i}>
              <fieldset disabled={disabled}>
                <legend>Step {i + 1}</legend>
                <div className="row">
                  <Field label="Channel">
                    {(p) => (
                      <select
                        {...p}
                        value={step.channel}
                        onChange={(e) =>
                          patch(i, { channel: e.target.value as Channel, messageTemplateId: '' })
                        }
                      >
                        {channels.map((c) => (
                          <option key={c} value={c}>
                            {channelLabels[c]}
                          </option>
                        ))}
                      </select>
                    )}
                  </Field>
                  <Field label="Template">
                    {(p) => (
                      <select
                        {...p}
                        value={step.messageTemplateId}
                        onChange={(e) => patch(i, { messageTemplateId: e.target.value })}
                      >
                        <option value="">Choose a template</option>
                        {options.map((t) => (
                          <option key={t.messageTemplateId} value={t.messageTemplateId}>
                            {t.name}
                          </option>
                        ))}
                      </select>
                    )}
                  </Field>
                  <Field
                    label="Wait (hours)"
                    hint={
                      formatDelay(step.delayHours) +
                      (i === 0 ? ' after enrolment' : ' after the previous step')
                    }
                  >
                    {(p) => (
                      <input
                        {...p}
                        type="number"
                        min={0}
                        value={step.delayHours}
                        onChange={(e) => patch(i, { delayHours: Number(e.target.value) })}
                      />
                    )}
                  </Field>
                </div>
                <div className="row">
                  <Field label="Send from (hour)">
                    {(p) => (
                      <input
                        {...p}
                        type="number"
                        min={0}
                        max={23}
                        value={step.sendWindowStartHour}
                        onChange={(e) => patch(i, { sendWindowStartHour: Number(e.target.value) })}
                      />
                    )}
                  </Field>
                  <Field
                    label="Send until (hour)"
                    hint={`${formatSendWindow(step.sendWindowStartHour, step.sendWindowEndHour)}, the prospect's time`}
                  >
                    {(p) => (
                      <input
                        {...p}
                        type="number"
                        min={1}
                        max={24}
                        value={step.sendWindowEndHour}
                        onChange={(e) => patch(i, { sendWindowEndHour: Number(e.target.value) })}
                      />
                    )}
                  </Field>
                  <div className="row">
                    <button
                      type="button"
                      className="btn btn-small"
                      disabled={i === 0}
                      aria-label={`Move step ${i + 1} up`}
                      onClick={() => onChange(moveStep(steps, i, -1))}
                    >
                      Up
                    </button>
                    <button
                      type="button"
                      className="btn btn-small"
                      disabled={i === steps.length - 1}
                      aria-label={`Move step ${i + 1} down`}
                      onClick={() => onChange(moveStep(steps, i, 1))}
                    >
                      Down
                    </button>
                    <button
                      type="button"
                      className="btn btn-small"
                      aria-label={`Remove step ${i + 1}`}
                      onClick={() => onChange(steps.filter((_, idx) => idx !== i))}
                    >
                      Remove step
                    </button>
                  </div>
                </div>
              </fieldset>
            </li>
          )
        })}
      </ol>
      <button
        type="button"
        className="btn"
        disabled={disabled || steps.length >= MAX_STEPS}
        onClick={() => onChange([...steps, newStep()])}
      >
        Add a step
      </button>
      <small>
        The send window is checked in the prospect&apos;s own time zone, and quiet hours (before
        8:00 or from 21:00) always apply on top of it.
      </small>
    </div>
  )
}

function NewSequence({ onCreated }: { onCreated: (id: string) => void }) {
  const create = useCreateSequence()
  const [name, setName] = useState('')
  const [description, setDescription] = useState('')
  const [steps, setSteps] = useState<WriteSequenceStepModel[]>([newStep()])
  const problem = stepsProblem(steps)

  function submit(event: FormEvent) {
    event.preventDefault()
    create.mutate(
      { name: name.trim(), description: description.trim() || undefined, steps },
      { onSuccess: (s) => onCreated(s.sequenceId) },
    )
  }

  return (
    <form className="panel stack" onSubmit={submit} aria-label="New sequence">
      <h2>New sequence</h2>
      <div className="row">
        <Field label="Name">
          {(p) => <input {...p} required value={name} onChange={(e) => setName(e.target.value)} />}
        </Field>
        <Field label="Description">
          {(p) => (
            <input {...p} value={description} onChange={(e) => setDescription(e.target.value)} />
          )}
        </Field>
      </div>
      <StepsEditor steps={steps} onChange={setSteps} disabled={false} />
      {problem && <small className="field-error">{problem}</small>}
      <InlineError error={create.error} />
      <button
        type="submit"
        className="btn btn-primary"
        disabled={create.isPending || !name.trim() || problem !== null}
      >
        {create.isPending ? 'Creating...' : 'Create sequence'}
      </button>
    </form>
  )
}

function Enrolments({ sequence }: { sequence: SequenceModel }) {
  const { can } = useAuth()
  const canEnrol = can('EnrollProspects')
  const list = useEnrollments({ sequenceId: sequence.sequenceId, pageSize: 25 })
  const pause = useEnrollmentAction('pause')
  const resume = useEnrollmentAction('resume')
  const remove = useEnrollmentAction('remove')
  const [removing, setRemoving] = useState<EnrollmentModel | null>(null)
  const [picked, setPicked] = useState<string[]>([])
  const [results, setResults] = useState<EnrollmentResultModel[] | null>(null)
  const enroll = useEnroll(sequence.sequenceId)

  return (
    <section className="panel stack" aria-labelledby="enrolments-h">
      <h2 id="enrolments-h">Prospects in this sequence</h2>
      {list.isLoading && <LoadingState />}
      {list.isError && <ErrorState error={list.error} onRetry={() => void list.refetch()} />}
      {list.data && list.data.items.length === 0 && <EmptyState title="Nobody is enrolled yet" />}
      {list.data && list.data.items.length > 0 && (
        <div className="table-wrap">
          <table>
            <caption className="sr-only">Enrolments</caption>
            <thead>
              <tr>
                <th scope="col">Prospect</th>
                <th scope="col">Status</th>
                <th scope="col">Step</th>
                <th scope="col">Next send</th>
                <th scope="col">
                  <span className="sr-only">Actions</span>
                </th>
              </tr>
            </thead>
            <tbody>
              {list.data.items.map((e) => {
                const live = e.status === 'Active' || e.status === 'Paused'
                return (
                  <tr key={e.enrollmentId}>
                    <td>
                      <Link to={`/prospects/${e.prospectId}`}>{e.prospectName}</Link>
                    </td>
                    <td>
                      <StatusBadge kind="enrollment" status={e.status} />
                    </td>
                    <td>
                      {Math.min(e.currentStepNumber, e.stepCount)} of {e.stepCount}
                    </td>
                    <td>{live ? formatDateTime(e.nextSendTimestamp) : (e.stoppedReason ?? '')}</td>
                    <td className="actions">
                      {canEnrol && live && (
                        <div className="row">
                          {e.status === 'Active' ? (
                            <button
                              type="button"
                              className="btn btn-small"
                              aria-label={`Pause ${e.prospectName}`}
                              disabled={pause.isPending}
                              onClick={() => pause.mutate(e.enrollmentId)}
                            >
                              Pause
                            </button>
                          ) : (
                            <button
                              type="button"
                              className="btn btn-small"
                              aria-label={`Resume ${e.prospectName}`}
                              disabled={resume.isPending}
                              onClick={() => resume.mutate(e.enrollmentId)}
                            >
                              Resume
                            </button>
                          )}
                          <button
                            type="button"
                            className="btn btn-small"
                            aria-label={`Remove ${e.prospectName}`}
                            onClick={() => setRemoving(e)}
                          >
                            Remove
                          </button>
                        </div>
                      )}
                    </td>
                  </tr>
                )
              })}
            </tbody>
          </table>
        </div>
      )}
      <InlineError error={pause.error ?? resume.error} />

      {canEnrol && (
        <div className="stack">
          <h3>Enrol prospects</h3>
          {!sequence.isActive && (
            <p className="field-hint">
              This sequence is switched off. Switch it on to enrol prospects.
            </p>
          )}
          <ProspectPicker selected={picked} onChange={setPicked} onlyEnrollable />
          <InlineError error={enroll.error} />
          <button
            type="button"
            className="btn btn-primary"
            disabled={!sequence.isActive || picked.length === 0 || enroll.isPending}
            onClick={() =>
              enroll.mutate(picked, {
                onSuccess: (r) => {
                  setResults(r.items)
                  setPicked([])
                },
              })
            }
          >
            {enroll.isPending ? 'Enrolling...' : `Enrol ${pluralise(picked.length, 'prospect')}`}
          </button>
          <small>
            Enrolling sends nothing by itself. Each step is checked against the contact gate when it
            comes due.
          </small>
          {results && (
            <ul className="plain-list" aria-label="Enrolment results">
              {results.map((r) => (
                <li key={r.prospectId}>
                  <span className={`badge ${r.enrolled ? 'tone-success' : 'tone-warning'}`}>
                    {r.enrolled ? 'Enrolled' : 'Not enrolled'}
                  </span>{' '}
                  {r.message}
                </li>
              ))}
            </ul>
          )}
        </div>
      )}

      {removing && (
        <ConfirmDialog
          title="Remove from sequence"
          danger
          confirmLabel="Remove from sequence"
          busy={remove.isPending}
          error={remove.error}
          consequence={
            <p>
              <strong>{removing.prospectName}</strong> leaves this sequence and none of its
              remaining steps will be sent. Messages already sent stay on the record. This cannot be
              undone; to start again you would enrol them afresh.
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

function SequenceDetail({ sequence }: { sequence: SequenceModel }) {
  const { can } = useAuth()
  const canManage = can('ManageSequences')
  const update = useUpdateSequence(sequence.sequenceId)
  const replace = useReplaceSteps(sequence.sequenceId)
  const [name, setName] = useState(sequence.name)
  const [description, setDescription] = useState(sequence.description ?? '')
  const [steps, setSteps] = useState(toWriteSteps(sequence.steps))
  const locked = !sequence.canEditSteps
  const problem = stepsProblem(steps)

  return (
    <div className="stack">
      <form
        className="panel stack"
        aria-label="Sequence details"
        onSubmit={(e) => {
          e.preventDefault()
          update.mutate({
            name: name.trim(),
            description: description.trim() || undefined,
            isActive: sequence.isActive,
          })
        }}
      >
        <h2>{sequence.name}</h2>
        <div className="row">
          <Field label="Name">
            {(p) => (
              <input
                {...p}
                required
                disabled={!canManage}
                value={name}
                onChange={(e) => setName(e.target.value)}
              />
            )}
          </Field>
          <Field label="Description">
            {(p) => (
              <input
                {...p}
                disabled={!canManage}
                value={description}
                onChange={(e) => setDescription(e.target.value)}
              />
            )}
          </Field>
        </div>
        <p>
          Owner {sequence.ownerName}. {pluralise(sequence.liveEnrollmentCount, 'prospect')} running.{' '}
          <span className={`badge ${sequence.isActive ? 'tone-success' : 'tone-muted'}`}>
            {sequence.isActive ? 'On' : 'Off'}
          </span>
        </p>
        <InlineError error={update.error} />
        {canManage && (
          <div className="row">
            <button type="submit" className="btn" disabled={update.isPending || !name.trim()}>
              Save details
            </button>
            <button
              type="button"
              className="btn"
              disabled={update.isPending}
              onClick={() =>
                update.mutate({
                  name: name.trim(),
                  description: description.trim() || undefined,
                  isActive: !sequence.isActive,
                })
              }
            >
              {sequence.isActive ? 'Switch off' : 'Switch on'}
            </button>
          </div>
        )}
      </form>

      <section className="panel stack" aria-labelledby="steps-edit-h">
        <h2 id="steps-edit-h">Steps</h2>
        {locked && (
          <p className="notice notice-warning">
            This sequence has been used, so its steps are frozen to keep the history of what was
            sent accurate. Create a new sequence to change them.
          </p>
        )}
        {locked ? (
          <ol className="plain-list">
            {(sequence.steps ?? []).map((s) => (
              <li key={s.sequenceStepId}>
                <strong>Step {s.stepNumber}</strong>: {channelLabels[s.channel]} &quot;
                {s.messageTemplateName}&quot; {formatDelay(s.delayHours)}
                {s.delayHours > 0 ? ' later' : ''},{' '}
                {formatSendWindow(s.sendWindowStartHour, s.sendWindowEndHour)}
              </li>
            ))}
          </ol>
        ) : (
          <StepsEditor steps={steps} onChange={setSteps} disabled={!canManage} />
        )}
        {!locked && problem && <small className="field-error">{problem}</small>}
        <InlineError error={replace.error} />
        {canManage && !locked && (
          <button
            type="button"
            className="btn btn-primary"
            disabled={replace.isPending || problem !== null}
            onClick={() => replace.mutate({ steps })}
          >
            {replace.isPending ? 'Saving...' : 'Save steps'}
          </button>
        )}
      </section>

      <Enrolments sequence={sequence} />
    </div>
  )
}

export default function SequencesPage() {
  const { can } = useAuth()
  const list = useSequences({ pageSize: 100 })
  const [selectedId, setSelectedId] = useState<string | null>(null)
  const [creating, setCreating] = useState(false)
  const detail = useSequence(selectedId)

  return (
    <>
      <PageHeader
        title="Sequences"
        subtitle="A sequence is a series of texts and emails with delays and send windows. Prospects are enrolled in it; nothing goes out unless the contact gate allows it."
        actions={
          can('ManageSequences') && (
            <button
              type="button"
              className="btn btn-primary"
              onClick={() => {
                setCreating(true)
                setSelectedId(null)
              }}
            >
              New sequence
            </button>
          )
        }
      />
      <div className="grid master-detail">
        <section aria-label="Sequences">
          {list.isLoading && <LoadingState />}
          {list.isError && <ErrorState error={list.error} onRetry={() => void list.refetch()} />}
          {list.data && list.data.items.length === 0 && (
            <EmptyState title="No sequences">
              {can('ManageSequences') ? 'Create the first one.' : 'None have been created yet.'}
            </EmptyState>
          )}
          {list.data && list.data.items.length > 0 && (
            <ul className="plain-list panel">
              {list.data.items.map((s) => (
                <li key={s.sequenceId}>
                  <button
                    type="button"
                    className="btn btn-quiet"
                    aria-current={selectedId === s.sequenceId}
                    onClick={() => {
                      setSelectedId(s.sequenceId)
                      setCreating(false)
                    }}
                  >
                    {s.name}
                  </button>
                  <div>
                    <small>
                      {pluralise(s.stepCount, 'step')}, {s.liveEnrollmentCount} running
                      {!s.isActive && ', off'}
                    </small>
                  </div>
                </li>
              ))}
            </ul>
          )}
        </section>
        <div>
          {!creating && !selectedId && (
            <EmptyState title="Choose a sequence">
              Pick one on the left to see its steps and who is in it.
            </EmptyState>
          )}
          {creating && (
            <NewSequence
              onCreated={(id) => {
                setCreating(false)
                setSelectedId(id)
              }}
            />
          )}
          {selectedId && detail.isLoading && <LoadingState />}
          {selectedId && detail.isError && (
            <ErrorState error={detail.error} onRetry={() => void detail.refetch()} />
          )}
          {selectedId && detail.data && (
            <SequenceDetail
              key={`${detail.data.sequenceId}-${detail.dataUpdatedAt}`}
              sequence={detail.data}
            />
          )}
        </div>
      </div>
    </>
  )
}
