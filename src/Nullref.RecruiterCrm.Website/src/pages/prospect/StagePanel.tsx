import { useState } from 'react'
import { useAuth } from '../../auth/auth'
import { ConfirmDialog } from '../../components/ConfirmDialog'
import { Field } from '../../components/Field'
import { InlineError } from '../../components/States'
import type { ProspectModel, ProspectStage } from '../../lib/api-types'
import { manualStages, stageLabels } from '../../lib/labels'
import { canReassign } from '../../lib/permissions'
import { stageLockReason } from '../../lib/prospectRules'
import { useChangeStage, useReassign, useUsers } from '../../lib/queries'

export function StagePanel({ prospect }: { prospect: ProspectModel }) {
  const { user, can } = useAuth()
  const change = useChangeStage(prospect.prospectId)
  const reassign = useReassign(prospect.prospectId)
  const users = useUsers()
  const [pending, setPending] = useState<ProspectStage | null>(null)
  const [reason, setReason] = useState('')

  const canEdit = can('EditProspects')
  const lock = stageLockReason(prospect.stage, can('ManageSuppression'))

  function choose(stage: ProspectStage) {
    if (stage === prospect.stage) return
    if (stage === 'DoNotContact') {
      setPending(stage)
      return
    }
    change.mutate({ stage })
  }

  return (
    <section className="panel" aria-labelledby="stage-h">
      <h2 id="stage-h">Stage and owner</h2>
      <div className="row">
        <Field label="Stage" hint={lock ?? undefined}>
          {(p) => (
            <select
              {...p}
              value={prospect.stage}
              disabled={!canEdit || lock !== null || change.isPending}
              onChange={(e) => choose(e.target.value as ProspectStage)}
            >
              {prospect.stage === 'HandedOff' && (
                <option value="HandedOff">{stageLabels.HandedOff}</option>
              )}
              {manualStages.map((s) => (
                <option key={s} value={s}>
                  {stageLabels[s]}
                </option>
              ))}
            </select>
          )}
        </Field>
        {canReassign(user) && (
          <Field label="Owner">
            {(p) => (
              <select
                {...p}
                value={prospect.ownerUserId}
                disabled={reassign.isPending}
                onChange={(e) => reassign.mutate({ ownerUserId: e.target.value })}
              >
                {users.data?.items
                  .filter((u) => u.isActive && u.role !== 'Viewer')
                  .map((u) => (
                    <option key={u.userId} value={u.userId}>
                      {u.firstName} {u.lastName}
                    </option>
                  ))}
              </select>
            )}
          </Field>
        )}
      </div>
      <InlineError error={change.error && !pending ? change.error : reassign.error} />
      {pending && (
        <ConfirmDialog
          title="Mark as do not contact"
          danger
          confirmLabel="Mark do not contact"
          busy={change.isPending}
          error={change.error}
          consequence={
            <p>
              Every email address and phone number of{' '}
              <strong>
                {prospect.firstName} {prospect.lastName}
              </strong>{' '}
              is added to the suppression list in the same save, so they cannot be messaged by
              anyone, even if sourced again. Only an administrator can take them out of this stage,
              and that does not lift the suppressions: those are removed one by one in Admin.
            </p>
          }
          onCancel={() => setPending(null)}
          onConfirm={() =>
            change.mutate(
              { stage: pending, reason: reason.trim() || undefined },
              { onSuccess: () => setPending(null) },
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
