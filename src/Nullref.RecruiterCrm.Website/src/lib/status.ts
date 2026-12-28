import type { EnrollmentStatus, HandoffSyncStatus, MessageStatus, ProspectStage } from './api-types'
import { enrollmentLabels, handoffLabels, messageStatusLabels, stageLabels } from './labels'

/**
 * One mapping from every status the UI shows to its text and tone. `StatusBadge` is the only
 * component that renders it, so the same status looks the same on every page. The tone is a CSS
 * class (`tone-*`, defined from design tokens in index.css); the text always carries the meaning, so
 * colour is never the only signal.
 */
export type Tone = 'neutral' | 'info' | 'success' | 'warning' | 'danger' | 'muted'

export type StatusKind = 'stage' | 'enrollment' | 'message' | 'handoff'

export interface StatusView {
  text: string
  tone: Tone
}

const stageTones: Record<ProspectStage, Tone> = {
  Unknown: 'muted',
  New: 'neutral',
  Contacted: 'info',
  Engaged: 'info',
  Interested: 'success',
  HandedOff: 'success',
  NotInterested: 'muted',
  DoNotContact: 'danger',
}
const enrollmentTones: Record<EnrollmentStatus, Tone> = {
  Unknown: 'muted',
  Active: 'success',
  Paused: 'warning',
  Completed: 'neutral',
  StoppedByReply: 'info',
  StoppedByOptOut: 'danger',
}
const messageTones: Record<MessageStatus, Tone> = {
  Unknown: 'muted',
  Queued: 'neutral',
  Sent: 'info',
  Delivered: 'success',
  Failed: 'danger',
  Received: 'info',
  Blocked: 'warning',
}
const handoffTones: Record<HandoffSyncStatus, Tone> = {
  Unknown: 'muted',
  Queued: 'warning',
  Synced: 'success',
  Failed: 'danger',
}

export function stageView(stage: ProspectStage): StatusView {
  return { text: stageLabels[stage], tone: stageTones[stage] }
}
export function enrollmentView(status: EnrollmentStatus): StatusView {
  return { text: enrollmentLabels[status], tone: enrollmentTones[status] }
}
export function messageView(status: MessageStatus): StatusView {
  return { text: messageStatusLabels[status], tone: messageTones[status] }
}
export function handoffView(status: HandoffSyncStatus): StatusView {
  return { text: handoffLabels[status], tone: handoffTones[status] }
}
