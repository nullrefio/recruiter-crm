/**
 * The words on the public home page, written for executives and stakeholders. Plain claims only: no
 * figures, no results, nothing the repo docs do not support. The status of each piece of work is the
 * one recorded in AGENTS.md ("Known gaps / verification status"); change it here only when that
 * changes. The five-step flow reuses the titles in `howItWorksContent.ts` so the two pages agree.
 */

export const hero = {
  title: 'Recruit ahead of the application. Keep every message defensible.',
  lead: 'Recruiter CRM sits in front of HireHub. It finds clinicians in the public provider registry, contacts only the ones who agreed, logs every touch, and hands the interested ones to your hiring pipeline.',
  note: 'A proof of concept. Nothing is sent by default.',
}

export interface GateExample {
  person: string
  channel: string
  allowed: boolean
  reason: string
}

/** Made-up people, shown as an illustration of what the contact gate answers for each message. */
export const gateExamples: GateExample[] = [
  {
    person: 'Dr. Rivera',
    channel: 'Email',
    allowed: true,
    reason: 'Agreed to email. The date, the method and the wording they saw are on file.',
  },
  {
    person: 'Dr. Okafor',
    channel: 'Text message, 7:40 am where she is',
    allowed: false,
    reason: 'Quiet hours. Messages go out between 8:00 am and 9:00 pm in the prospect’s own time zone.',
  },
  {
    person: 'Dr. Lindqvist',
    channel: 'Text message to a practice line',
    allowed: false,
    reason: 'Numbers from the provider registry are practice lines, and a practice line is never texted.',
  },
  {
    person: 'Dr. Tanaka',
    channel: 'Email',
    allowed: false,
    reason: 'On the do-not-contact list, which applies to every channel and every sequence.',
  },
]

export interface Point {
  title: string
  body: string
}

export const caseIntro =
  'Outreach to clinicians has two costs that rarely show on a report: follow-up that slips, and messages nobody can later show were allowed. Recruiter CRM works on both, at the step before anyone applies.'

export const outcomes: Point[] = [
  {
    title: 'More conversations with people who want them',
    body: 'Sequences send the follow-up texts and emails on a schedule. A reply stops the sequence and gives the recruiter a task, so their time goes to clinicians who answered, not to chasing the ones who did not.',
  },
  {
    title: 'Outreach you can defend',
    body: 'Consent is recorded with the wording the prospect saw. One contact gate checks consent, the do-not-contact list, quiet hours and practice lines before anything goes out, so no recruiter has to remember the rules. A STOP reply opts the person out at once.',
  },
  {
    title: 'One record from first search to hire',
    body: 'Every message, call and note sits on one timeline, so a prospect can change hands without losing the history. Interested people reach HireHub through a recorded hand-off with a retry if it fails, and cold outreach stays out of the hiring system.',
  },
]

export interface FlowStep {
  title: string
  line: string
}

/** Titles must match `steps` in howItWorksContent.ts (a test checks it). */
export const flow: FlowStep[] = [
  { title: 'Find', line: 'Search the provider registry by specialty, state or distance.' },
  { title: 'Get consent', line: 'Record how and when the prospect agreed to hear from you.' },
  { title: 'Reach out', line: 'Texts and emails on a schedule, each one checked by the gate.' },
  { title: 'Log everything', line: 'Replies stop the sequence and create a follow-up.' },
  { title: 'Hand off', line: 'Interested prospects move to HireHub as candidates.' },
]

export interface Contrast {
  topic: string
  before: string
  after: string
}

export const contrasts: Contrast[] = [
  {
    topic: 'Who may be contacted',
    before: 'Each recruiter decides, from memory.',
    after: 'The contact gate decides and shows the reason.',
  },
  {
    topic: 'Consent',
    before: 'Rarely recorded, or kept in someone’s notes.',
    after: 'Recorded per channel with the date, the method and the wording shown.',
  },
  {
    topic: 'Opt-outs',
    before: 'Depend on someone updating a list.',
    after: 'A STOP reply or an unsubscribe suppresses the person everywhere.',
  },
  {
    topic: 'Follow-up',
    before: 'Manual reminders.',
    after: 'Sequences with delays and send windows. A reply stops them.',
  },
  {
    topic: 'History',
    before: 'Lives in one person’s inbox.',
    after: 'One timeline per prospect, visible to the team according to role.',
  },
  {
    topic: 'Hand-off to hiring',
    before: 'Copy and paste, with no record.',
    after: 'A recorded hand-off to HireHub with its sync status and a retry.',
  },
]

export const controls: Point[] = [
  {
    title: 'Sending is off until you switch it on',
    body: 'Text and email each have their own switch, off by default, set in server configuration and never from the website. A banner on every signed-in page says which mode is active.',
  },
  {
    title: 'See what would be sent',
    body: 'In log-only mode every message is written to an outbox instead of being sent, so a team can review the real wording and timing before any provider is connected.',
  },
  {
    title: 'Access by role',
    body: 'Admin, team lead, recruiter and viewer. Recruiters see their own prospects and team leads see their team’s.',
  },
  {
    title: 'A paper trail',
    body: 'Consent records, the activity timeline and the hand-off record answer who contacted whom, when, and on what basis.',
  },
]

export const pilotIntro =
  'No results are claimed on this page. A pilot would take a baseline first, then track:'

export const measures: string[] = [
  'How many prospects reach each stage: contacted, engaged, interested, handed off.',
  'Days from first contact to hand-off.',
  'The opt-out rate, and how many messages the gate stopped.',
  'Recruiter time spent on follow-up admin, against the baseline.',
]

export type Readiness = 'Built' | 'Built, not yet run live' | 'Needed before real use'

export interface StatusItem {
  status: Readiness
  body: string
}

export const status: StatusItem[] = [
  {
    status: 'Built',
    body: 'The whole workflow from search to hand-off, with role-based access and a demonstration dataset.',
  },
  {
    status: 'Built, not yet run live',
    body: 'Texts through Twilio, email through Amazon SES, search in NpiData and hand-off to HireHub. No real message has been sent.',
  },
  {
    status: 'Needed before real use',
    body: 'Legal review of the consent wording, US carrier registration (A2P 10DLC) for texting, a live run against each provider, and production set-up: TLS, backups and monitoring.',
  },
]

export const nextStep = {
  title: 'Proposed next step: a bounded pilot',
  body: 'One team, one channel, a list of people who have agreed to hear from you, a baseline taken beforehand and a review at the end. Email first is the simpler start, because texting needs carrier registration.',
}
