# Ecosystem: where Recruiter CRM sits and how data moves

**Status: written from the code and the sibling repos' docs on 2026-10-24. Nothing here was run end to end; every integration marked "built" has only run against test stand-ins.** The reader-facing version of this text is the website's `How it works` page (`src/Nullref.RecruiterCrm.Website/src/pages/howItWorksContent.ts`) and the feature tour (`documentation/index.html`). Those three must say the same thing: change the content file first and mirror it.

## The funnel

```
NpiData  ----->  Recruiter CRM  ----->  HireHub
(registry)       (before applying)      (after interest: candidates, jobs, hiring)
                      |
                      +-- job boards   (planned, optional: "new jobs near you")
                      +-- resume parser (planned, optional: a CV a prospect sends back)
```

Recruiter CRM works **before** a person applies (prospects). HireHub, the applicant tracking system, works **after** (candidates tied to jobs). A prospect who shows interest is handed to HireHub as a candidate.

### Why it is a separate system

- NpiData prospects have no job or application, which does not fit an applicant tracking system.
- Cold outreach carries consent, opt-out, suppression and quiet-hours rules, enforced in one place (the `CanContact` gate), that an ATS does not normally need.
- Keeping it apart keeps that compliance risk away from the hiring system. Only people who have shown interest cross over.

## Data flow

| From | To | What moves | How | Built | Switched on by |
|---|---|---|---|---|---|
| NpiData | Recruiter CRM | Individual providers matching a search: name, NPI, credential, specialty, practice address, **practice** phone, distance | `INpiDataGateway` over the generated `Nullref.NpiData.ApiClient`, named arguments only, never throws; `Features/Sourcing` | Built, never run against a real NpiData | `NpiData:BaseUrl` (empty: every search answers "NpiData is not configured") |
| Recruiter CRM | HireHub | One candidate per hand-off: first name, last name, personal email, personal phone. Nothing else (no stage, notes, activity, consent or suppression) | `handoff` table queue, `HandoffSyncJob`, `IHirehubGateway` over `Nullref.HireHub.IntegrationApi.ApiClient`; batch upsert, external id = prospect id, safe to repeat | Built, never run against HireHub; the real gateway has no test | `Hirehub:Enabled=true` **and** `Hirehub:ApiToken` **and** a parseable `Hirehub:BaseUrl`. Off by default: rows stay `Queued` |
| Recruiter CRM | Twilio / Amazon SES | Outbound text and email | `IMessageSender` in `Integrations.Messaging`, reached only by `MessageDeliveryService` after the gate | Built, never run against either provider | `Messaging:SmsEnabled`, `Messaging:EmailEnabled` (separate, both false by default; log-only sender otherwise) plus the provider's own settings |
| Twilio / Amazon SES | Recruiter CRM | Replies, delivery status, STOP, bounces, complaints | Signed anonymous webhooks under `/api/v1/webhook/...`, `GET`/`POST /unsubscribe/{token}` | Built, never run against either provider | The URLs configured at the provider; `Messaging:Twilio:InboundUrl`/`StatusCallbackUrl` and `Messaging:Email:SnsTopicArn` for signature checks |
| Job boards | Recruiter CRM | Open jobs for a "new jobs near you" merge field | Not built | **Planned, optional** | Would be `JobBoards:Enabled` (default off). Findings and design: [`phase4-extras.md`](phase4-extras.md) |
| Resume parsers (ResumeParser, Docuparse) | Recruiter CRM | The content of a CV a prospect sends back | Not built; no code, no design beyond "a reply attachment is parsed" | **Planned, optional** | n/a |
| Timesheets | Recruiter CRM | Assignment end dates for an "assignment ending" trigger | Not built, blocked: Timesheets exposes none | **Blocked**, see [`phase4-extras.md`](phase4-extras.md) | n/a |

## What each companion gives and refuses

- **NpiData** gives a practice address and a practice phone only. NPPES has no personal email or mobile number, so a prospect has no contact point until a recruiter enters one or the prospect gives one. A practice phone is stored as kind `Practice` and is never texted. Details and the signature risk: [`sources.md`](sources.md).
- **HireHub** requires an email on a candidate. A prospect with no active personal email cannot be handed off; `HandoffService.HandOff` refuses and the sync fails a row whose email has since gone, without calling HireHub. Details: [`sources.md`](sources.md).
- **Twilio / SES**: see [`messaging.md`](messaging.md).

## Settings that turn each integration on

All are environment variables with `__` as the section separator (`Messaging__SmsEnabled`). The deploy template is [`deploy-example/.env.example`](../../deploy-example/.env.example); every one defaults to off or empty.

| Integration | Setting(s) | Default |
|---|---|---|
| NpiData search | `NpiData__BaseUrl` | empty (off) |
| Text sending | `Messaging__SmsEnabled`, `Messaging__Twilio__AccountSid`, `__AuthToken`, `__FromNumber` or `__MessagingServiceSid` | false (log-only) |
| Email sending | `Messaging__EmailEnabled`, `Messaging__Email__Region`, `__AccessKeyId`, `__SecretAccessKey`, `__FromAddress`, `Messaging__PublicBaseUrl`, `Messaging__UnsubscribeSigningKey`, `Messaging__PostalAddress` | false (log-only) |
| Inbound webhooks | `Messaging__Twilio__InboundUrl`, `__StatusCallbackUrl`, `Messaging__Email__SnsTopicArn` | empty (every signature check refuses) |
| HireHub hand-off | `Hirehub__Enabled`, `Hirehub__ApiToken`, `Hirehub__BaseUrl` | false |
| Recurring jobs (dispatch, hand-off sync) | `RecurringJobs__Enabled` | true |
| Job boards | none yet | not built |

## Known gaps / verification status

- Every "built" row has been exercised only through unit and in-memory tests with stubs. None has met its real counterpart.
- The job-board and resume-parser entries on the website use generic wording; no specific product is named.
- The website text and this page can drift: they are three hand-maintained copies of one story.
