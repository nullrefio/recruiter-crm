/**
 * The words on the public "How it works" page and the ecosystem strip. Feature and value language
 * only. The statuses are the honest state recorded in the repo docs (documentation/tech-docs/sources.md
 * and messaging.md): "built" means the code exists, not that it has been run against the live service.
 * Change this file, not the page, and mirror the change in documentation/ecosystem.
 */
export interface FunnelStage {
  name: string
  summary: string
  current?: boolean
}

export const ecosystemFunnel: FunnelStage[] = [
  {
    name: 'NpiData',
    summary: 'The public provider registry. Where clinicians are found.',
  },
  {
    name: 'Recruiter CRM',
    summary: 'Before anyone applies: prospects, consent-based outreach, every contact logged.',
    current: true,
  },
  {
    name: 'HireHub',
    summary: 'After: candidates tied to jobs, screening, the hiring pipeline.',
  },
]

export type Availability = 'Built, not yet run live' | 'Planned, optional'

export interface Companion {
  name: string
  role: string
  availability: Availability
  detail: string
}

export const companions: Companion[] = [
  {
    name: 'NpiData',
    role: 'Finds prospects',
    availability: 'Built, not yet run live',
    detail:
      'Search the public provider registry by specialty, state, or distance from a ZIP code, then add the people you want as prospects. The registry gives a practice address and a practice phone line only, never a personal email or mobile number, and a practice line is never texted.',
  },
  {
    name: 'HireHub',
    role: 'Takes over after interest',
    availability: 'Built, not yet run live',
    detail:
      'When a prospect says they want to hear about roles, hand them off. They arrive in HireHub as a candidate with their name, personal email and phone, ready to be tied to a job. Nothing else travels with them.',
  },
  {
    name: 'Job boards',
    role: 'Fills "new jobs near you" messages',
    availability: 'Planned, optional',
    detail:
      'Open roles from job boards could be merged into a message as a "new jobs near you" line. This is not built.',
  },
  {
    name: 'Resume parsers',
    role: 'Reads a CV a prospect sends back',
    availability: 'Planned, optional',
    detail:
      'If a prospect replies with a CV, a resume parser could read it so the recruiter does not retype it. This is not built.',
  },
]

export interface Reason {
  title: string
  body: string
}

export const whySeparate: Reason[] = [
  {
    title: 'A prospect is not an applicant',
    body: 'People found in the registry have no job and no application. An applicant tracking system is built around candidates tied to jobs, so prospects do not fit there.',
  },
  {
    title: 'Cold outreach has its own rules',
    body: 'Consent, opt-out, a do-not-contact list and quiet hours apply to messages sent before anyone has applied. That whole rule set lives in one place here, the contact gate.',
  },
  {
    title: 'The hiring system stays clean',
    body: 'Keeping outreach apart keeps its compliance risk away from HireHub. Only people who have shown interest are handed over.',
  },
]

export interface Step {
  title: string
  body: string
}

export const steps: Step[] = [
  {
    title: 'Find',
    body: 'Search NpiData by specialty, state or distance and add the clinicians you want as prospects. Anyone already a prospect is flagged, not duplicated.',
  },
  {
    title: 'Get consent',
    body: 'Add a personal email or mobile number and record how and when the prospect agreed to hear from you, with the wording they saw.',
  },
  {
    title: 'Reach out',
    body: 'Enrol prospects in a sequence of texts and emails with delays and send windows. Every message passes the contact gate first.',
  },
  {
    title: 'Log everything',
    body: 'Every message, reply, call and note lands on the prospect timeline. A reply stops the sequence and creates a follow-up for the recruiter.',
  },
  {
    title: 'Hand off',
    body: 'When a prospect is interested, hand them to HireHub as a candidate. Their sequences end and nothing further is sent from here.',
  },
]

export const values: Reason[] = [
  {
    title: 'Nothing is sent without consent',
    body: 'A text or email goes out only if the prospect agreed, is not on the suppression list and it is not quiet hours where they are.',
  },
  {
    title: 'One gate for every contact',
    body: 'Sequences, hand-offs and one-off messages all ask the same contact gate, and the profile shows its answer and the reason for each channel.',
  },
  {
    title: 'Every contact is logged',
    body: 'Messages, replies, calls and notes are on one timeline, so anyone picking up a prospect sees the whole history.',
  },
  {
    title: 'Nothing falls between sourcing and hiring',
    body: 'A prospect moves from first search to a HireHub candidate with a recorded hand-off, its sync status and a retry if it fails.',
  },
]

export const honesty = [
  'Recruiter CRM is a proof of concept, not a live service.',
  'By default nothing is actually sent. Messages are written to a log-only outbox, and the Outbox page shows exactly what would have gone out.',
  'Real sending is switched on only by server configuration, never from this website.',
]
