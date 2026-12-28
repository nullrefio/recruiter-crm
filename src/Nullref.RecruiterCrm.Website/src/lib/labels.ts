import type {
  ActivityType,
  Channel,
  ConsentMethod,
  ConsentStatus,
  ContactDecisionReason,
  ContactPointKind,
  ContactPointSource,
  ContactPointType,
  Direction,
  EnrollmentStatus,
  FollowUpTaskView,
  HandoffSyncStatus,
  MessageStatus,
  Permission,
  ProspectStage,
  SuppressionReason,
  UserRole,
} from './api-types'

/**
 * Display names for the API's enum values. They mirror the `[Display(Name = ...)]` attributes in
 * `Nullref.RecruiterCrm.Domain.Types`; the `Record` types make a missing entry a compile error when
 * a value is added to the wire types. Enums are compared as their string names everywhere.
 */
export const stageLabels: Record<ProspectStage, string> = {
  Unknown: 'Unknown',
  New: 'New',
  Contacted: 'Contacted',
  Engaged: 'Engaged',
  Interested: 'Interested',
  HandedOff: 'Handed off',
  NotInterested: 'Not interested',
  DoNotContact: 'Do not contact',
}
export const channelLabels: Record<Channel, string> = {
  Unknown: 'Unknown',
  Sms: 'Text message',
  Email: 'Email',
}
export const activityLabels: Record<ActivityType, string> = {
  Unknown: 'Unknown',
  Call: 'Call',
  Email: 'Email',
  Text: 'Text message',
  Note: 'Note',
  Meeting: 'Meeting',
}
export const directionLabels: Record<Direction, string> = {
  Unknown: 'Not applicable',
  Outbound: 'Outbound',
  Inbound: 'Inbound',
}
export const enrollmentLabels: Record<EnrollmentStatus, string> = {
  Unknown: 'Unknown',
  Active: 'Active',
  Paused: 'Paused',
  Completed: 'Completed',
  StoppedByReply: 'Stopped by reply',
  StoppedByOptOut: 'Stopped by opt-out',
}
export const messageStatusLabels: Record<MessageStatus, string> = {
  Unknown: 'Unknown',
  Queued: 'Queued',
  Sent: 'Sent',
  Delivered: 'Delivered',
  Failed: 'Failed',
  Received: 'Received',
  Blocked: 'Blocked',
}
export const handoffLabels: Record<HandoffSyncStatus, string> = {
  Unknown: 'Unknown',
  Queued: 'Queued',
  Synced: 'Synced',
  Failed: 'Failed',
}
export const consentStatusLabels: Record<ConsentStatus, string> = {
  Unknown: 'Unknown',
  Granted: 'Granted',
  Withdrawn: 'Withdrawn',
  Pending: 'Pending',
}
export const consentMethodLabels: Record<ConsentMethod, string> = {
  Unknown: 'Unknown',
  WebForm: 'Web form',
  WrittenForm: 'Written form',
  Verbal: 'Verbal',
  InboundReply: 'Inbound reply',
  EmailConfirmation: 'Email confirmation',
}
export const contactKindLabels: Record<ContactPointKind, string> = {
  Unknown: 'Unknown',
  Personal: 'Personal',
  Practice: 'Practice line',
}
export const contactTypeLabels: Record<ContactPointType, string> = {
  Unknown: 'Unknown',
  Email: 'Email',
  Phone: 'Phone',
}
export const contactSourceLabels: Record<ContactPointSource, string> = {
  Unknown: 'Unknown',
  Entered: 'Entered by recruiter',
  ProvidedByProspect: 'Provided by prospect',
  Nppes: 'NPPES',
  Import: 'Import',
}
export const suppressionLabels: Record<SuppressionReason, string> = {
  Unknown: 'Unknown',
  OptOut: 'Opted out',
  Unsubscribed: 'Unsubscribed',
  Bounced: 'Bounced',
  Complaint: 'Complaint',
  Manual: 'Manual',
}
export const roleLabels: Record<UserRole, string> = {
  Unknown: 'Unknown',
  Admin: 'Admin',
  TeamLead: 'Team lead',
  Recruiter: 'Recruiter',
  Viewer: 'Viewer',
}
export const decisionReasonLabels: Record<ContactDecisionReason, string> = {
  Unknown: 'Unknown',
  Allowed: 'Allowed',
  DoNotContactStage: 'Do not contact',
  NoContactPoint: 'No contact point',
  ContactPointInactive: 'Contact point inactive',
  PracticeLineNotTextable: 'Practice line cannot be texted',
  Suppressed: 'Suppressed',
  NoConsent: 'No consent',
  ConsentWithdrawn: 'Consent withdrawn',
  TimeZoneUnknown: 'Time zone unknown',
  QuietHours: 'Quiet hours',
  UnsupportedChannel: 'Unsupported channel',
}
export const followUpViewLabels: Record<FollowUpTaskView, string> = {
  Unknown: 'Open',
  Open: 'Open',
  DueToday: 'Due today',
  Overdue: 'Overdue',
  Done: 'Done',
  All: 'All',
}
export const permissionLabels: Record<Permission, string> = {
  Unknown: 'Unknown',
  ViewOwnProspects: 'View own prospects',
  ViewTeamProspects: 'View team prospects',
  ViewAllProspects: 'View all prospects',
  EditProspects: 'Edit prospects',
  SourceProspects: 'Source prospects',
  HandOffProspects: 'Hand off prospects',
  ManageConsent: 'Manage consent',
  ManageSuppression: 'Manage suppression list',
  LogActivity: 'Log activity',
  ManageFollowUps: 'Manage follow-ups',
  ViewTemplates: 'View templates',
  ManageTemplates: 'Manage templates',
  ViewSequences: 'View sequences',
  ManageSequences: 'Manage sequences',
  EnrollProspects: 'Enrol prospects',
  SendMessages: 'Send messages',
  ViewOutbox: 'View outbox',
  ManageUsers: 'Manage users',
  ManageTeams: 'Manage teams',
  ManageSettings: 'Manage settings',
}

/** The values a person can pick, in the order the domain lists them (no `Unknown`). */
export const prospectStages: ProspectStage[] = [
  'New',
  'Contacted',
  'Engaged',
  'Interested',
  'HandedOff',
  'NotInterested',
  'DoNotContact',
]
/** Stages a person may set by hand: the API refuses HandedOff (it belongs to the hand-off). */
export const manualStages: ProspectStage[] = prospectStages.filter((s) => s !== 'HandedOff')
export const suppressionReasons: SuppressionReason[] = [
  'OptOut',
  'Unsubscribed',
  'Bounced',
  'Complaint',
  'Manual',
]
export const consentMethods: ConsentMethod[] = [
  'WebForm',
  'WrittenForm',
  'Verbal',
  'InboundReply',
  'EmailConfirmation',
]
export const activityTypesLoggable: ActivityType[] = ['Call', 'Note', 'Meeting']
export const channels: Channel[] = ['Sms', 'Email']

/** Sequence statuses from which a prospect can still be enrolled (WebsiteApi/Enrollment rules). */
export const enrollableStages: ProspectStage[] = ['New', 'Contacted', 'Engaged', 'Interested']
