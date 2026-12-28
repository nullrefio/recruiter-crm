import type { ProspectModel, ProspectStage } from './api-types'

/** The API refuses a hand-off without an active personal email (HireHub requires one). */
export function handoffBlocker(prospect: ProspectModel): string | null {
  if (prospect.stage === 'DoNotContact') return 'This prospect is marked do not contact.'
  if (prospect.stage === 'HandedOff') return 'Already handed off.'
  const hasEmail = (prospect.contactPoints ?? []).some(
    (c) => c.type === 'Email' && c.kind === 'Personal' && c.isActive,
  )
  if (!hasEmail) return 'Add an active personal email first: HireHub needs one for every candidate.'
  return null
}

/**
 * The API forbids setting HandedOff by hand, changing a handed-off prospect, and leaving Do not
 * contact without the suppression permission. The select mirrors that by being disabled.
 */
export function stageLockReason(stage: ProspectStage, canLeaveDnc: boolean): string | null {
  if (stage === 'HandedOff') return 'The stage of a handed-off prospect is managed by the hand-off.'
  if (stage === 'DoNotContact' && !canLeaveDnc)
    return 'Only an administrator can take a prospect out of do not contact.'
  return null
}
