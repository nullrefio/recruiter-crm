# Messaging decisions and compliance

**Status: decisions recorded from the original recommendations; the signature schemes below are from
general knowledge of each provider and are NOT checked against the providers' current docs.**
Check each one before the real provider is exercised (step 9 built the senders, step 10 the webhooks). Nothing here sends a real message by default. See "Step 9: what was built" below for what is real and what is not. What the product enforces and what is not done (A2P 10DLC, legal review) is collected in [`compliance.md`](compliance.md); the data flow between the sites is in [`ecosystem.md`](ecosystem.md).

## Decisions D1 to D10

All ten are taken as originally recommended. The user said "implement the plan" without answering them
one by one, so these are assumptions; change any of them if you disagree.

| # | Decision taken |
|---|---|
| D1 | Single-tenant, `Brand` lookup |
| D2 | Admin, TeamLead, Recruiter, Viewer |
| D3 | Log-only sender by default. SMS: Twilio. Email: **Amazon SES** (assumption: the deploy target is Lightsail, so it keeps one cloud account; Postmark or SendGrid are equal in the interface). |
| D4 | No SMS without a recorded consent; STOP / UNSUBSCRIBE opt out at once; quiet hours by recipient time zone; A2P 10DLC not done |
| D5 | Unsubscribe link + postal address on marketing email; one global suppression list |
| D6 | Entered or given data only; practice phones never texted |
| D7 | `DispatchDueSteps()` first, then `SequenceDispatchJob` every 5 minutes |
| D8 | Anonymous webhook endpoints verify the provider signature and are rate limited |
| D9 | `Messaging:SmsEnabled`, `Messaging:EmailEnabled`, separate, off by default |
| D10 | API port 6270, website 5714; `Nullref.*` 2026.922.700; MediatR 11.x |

## Webhook signature schemes (to verify before building)

- **Twilio:** header `X-Twilio-Signature`, an HMAC-SHA1 over the full request URL plus the sorted
  POST parameters, keyed by the account auth token, base64. Compare in constant time.
- **Amazon SES:** delivery and reply events arrive via SNS. Verify the SNS message signature
  (certificate URL on `amazonaws.com`, signature over the canonical fields) and confirm the
  subscription. Inbound email replies need SES receiving rules; this is more setup than SMS.
- **Replay:** every webhook is idempotent by provider message id plus event type.

## Compliance prerequisites (not done, by design)

- **US A2P 10DLC registration** (brand and campaign) is required before any real US SMS. The POC
  does not register. Recorded as a gap.
- **TCPA / consent:** consent must be written down per number and channel with the wording shown.
  The `consent_record` table exists for this; legal review of the wording has not happened.
- **CAN-SPAM:** unsubscribe link and a physical postal address on commercial email.
- **Healthcare recruiting note:** none of this is legal advice and has had no legal review.

## Step 9: what was built (real versus stub)

**Nothing in this section has been compiled or run, and no request has ever been made to Twilio or AWS.**

### How a message gets out

`SequenceDispatchJob` (every `Messaging:DispatchIntervalMinutes`, default 5) calls `DispatchDueSteps()`. For each due step,
`MessageDeliveryService` asks the contact gate (`CanContact`), checks the step's send window in the recipient's time zone, composes
the text, saves a `Queued` message row, **asks the gate again for the same contact point**, and only then hands the message to a sender. The
result is written to the `message` row, and an `activity` row goes in the same save. No other class in Services.Core can reach a sender; a test fails if one can.

### The kill switches (D9)

| Setting | Default | Off means | On means |
|---|---|---|---|
| `Messaging:SmsEnabled` | false | texts go to the **log-only sender**: the message row is `Sent` with provider `LogOnly`, the activity says "Logged, not sent" | texts go through Twilio |
| `Messaging:EmailEnabled` | false | email goes to the log-only sender | email goes through the email provider |

They are separate, parsed strictly (only the word `true` switches one on), read at start-up (change the setting and restart), and shown to the UI by
`IMessagingStatusService.GetStatus()` (any signed-in user; no secret in the answer). A switch that is **on** while its provider is **not configured**
fails every message with `NotConfigured` rather than falling back to log-only; the status model says whether each provider is configured.

### What is real

| Piece | State |
|---|---|
| Gate, send window, composition, outbox rows, activities, enrolment advance, retries, pause, crash recovery | Real, unit-tested against the in-memory provider with fake senders |
| Log-only sender | Real. The default. Delivers nothing |
| Twilio sender | **Real code, never run.** `POST {BaseUrl}/2010-04-01/Accounts/{AccountSid}/Messages.json`, HTTP Basic (sid:token), form fields `To`, `Body`, and `From` or `MessagingServiceSid` (and `StatusCallback` when set). Answer: 2xx with `sid`; otherwise `code` and `message`. Written from general knowledge, unverified |
| Email: `EmailMessageSender` | Real. Refuses an email with no unsubscribe link, no subject or body, or a line break in the recipient or subject, then calls the transport |
| Email: `SesEmailTransport` | **Real code, never run.** SES v2 `POST https://email.{region}.amazonaws.com/v2/email/outbound-emails`, JSON body (`FromEmailAddress`, `Destination.ToAddresses`, `Content.Simple` with subject, a text body and `List-Unsubscribe` headers, optional `ConfigurationSetName`), signed with SigV4. Unverified: the `Headers` list inside `Content.Simple`, the `x-amzn-ErrorType` error header, and that the account is out of the SES sandbox with a verified sender |
| `AwsSigV4` | Real, unit-tested. Its one fixed vector (AWS's "get-vanilla" case) was recalled from memory; if only that test fails, check the vector |
| A second email provider (Postmark, SendGrid) | Not built. It is another `IEmailTransport` and nothing else changes |
| Inbound webhooks, signature verification, delivery status, STOP/UNSUBSCRIBE handling | Services built in step 10 (see "Step 10" below) and exposed by `WebhookController` and `UnsubscribeController` (step 12, routes in `src/Nullref.RecruiterCrm.WebsiteApi/AGENTS.md`); never run against Twilio or AWS |
| A2P 10DLC registration, legal review of consent wording | Not done (see above) |

### Every email

Plain text. Carries the postal address (the prospect's brand's `PostalAddress`, else `Messaging:PostalAddress`) and a one-click unsubscribe link, in a footer
unless the template placed them with `{{postal_address}}` / `{{unsubscribe_url}}`. An email cannot be composed (even for the log-only sender) when
`Messaging:PublicBaseUrl`, `Messaging:UnsubscribeSigningKey` (at least 32 characters) or an address is missing; it is recorded as `Failed`, not sent. The message also
carries `List-Unsubscribe` and `List-Unsubscribe-Post: List-Unsubscribe=One-Click` headers.

**The unsubscribe link is `{PublicBaseUrl}/unsubscribe/{token}`.** The token is `base64url(contact point id).base64url(HMAC-SHA256(key, "unsub:v1:" + id))`
(`UnsubscribeToken` in Infrastructure). It names one contact point, never expires, and cannot be used for anything else. Step 10 built `UnsubscribeService` (verifies with `UnsubscribeToken.TryVerify`, withdraws email consent and suppresses in one save, accepts the one-click POST); step 12 added `UnsubscribeController` with `GET` and `POST /unsubscribe/{token}`, outside `/api`. Changing the signing key breaks every link already sent.

### Every text

Ends with "Reply STOP to opt out." unless the body already says STOP as a word. At most 1,600 characters including that line. Inbound STOP handling is in step 10, below.

### Failures

A refusal by the gate is a `Blocked` message row with the reason and counts as a recorded skip (the sequence moves on). A failed send is a `Failed` row and does **not** advance
the enrolment: it is retried after 30 minutes times the number of failures so far, and the third failure of one step pauses the enrolment with the reason in its stopped-reason column.
A run that dies mid-send leaves a `Queued` row; the next run marks it `Failed`/`Interrupted` and pauses the enrolment instead of sending again.

### Configuration

Environment variables use `__` (`Messaging__Twilio__AuthToken`). **Secrets are not in `appsettings.json` and must come from the environment:** `Messaging:Twilio:AuthToken`,
`Messaging:Email:SecretAccessKey` (and `SessionToken` for temporary credentials), `Messaging:UnsubscribeSigningKey`. The rest (`Twilio:AccountSid`, `FromNumber`,
`MessagingServiceSid`, `StatusCallbackUrl`; `Email:Region`, `AccessKeyId`, `FromAddress`, `ConfigurationSetName`, `EndpointOverride`; `PublicBaseUrl`, `PostalAddress`,
`DispatchIntervalMinutes`, `DispatchBatchSize`) are in the `Messaging` section. `RecurringJobs:Enabled=false` stops the dispatch timer.

Run **one** API instance: the dispatcher's guard against two processes sending the same step is a 10-minute lease, not a lock.

## Step 10: inbound webhooks

| Piece | State |
|---|---|
| Twilio signature check (`X-Twilio-Signature`) | Real. HMAC-SHA1 of the full public URL plus the form fields sorted by name (name then value concatenated), base64, constant-time compare. Checked against Twilio's documented example once. **The URL must be exactly the one configured in Twilio**; it is taken from `Messaging:Twilio:InboundUrl` / `StatusCallbackUrl`, never from the request, because a reverse proxy changes scheme and host |
| SNS signature check | Real code, never run against AWS. Certificate URL must be https on an `amazonaws.com` SNS host; string-to-sign built per message `Type`; SignatureVersion 1 = SHA1, 2 = SHA256; topic ARN must equal `Messaging:Email:SnsTopicArn`. A `SubscriptionConfirmation` is confirmed (GET of SubscribeURL, no redirects) only after the signature is verified |
| SES event parsing | Real code from memory of the event JSON; unverified against real events. Configure a configuration set with an SNS event destination for Send, Delivery, Bounce, Complaint, Reject; and optionally an SES receipt rule publishing inbound mail to the same topic |
| Replies, delivery status, opt-outs | Real, tested on the in-memory provider only |
| Rate limits | Settings `WebhookRateLimitPerMinute` (120) and `UnsubscribeRateLimitPerMinute` (30); the host registers the `webhooks` and `unsubscribe` policies in `RateLimiterInstaller` (step 12). Behind a reverse proxy the proxy's address must be in `ForwardedHeaders:KnownProxies`, or every caller shares one partition |

Behaviour choices:
- **Keywords:** STOP, UNSUBSCRIBE, CANCEL, END, QUIT, STOPALL as the whole message (case-insensitive, trimmed, trailing punctuation ignored). Twilio's own list is STOP, STOPALL, UNSUBSCRIBE, CANCEL, END, QUIT; Twilio blocks those at the carrier layer anyway, so ours is a backstop. START and HELP are not handled.
- A STOP withdraws SMS consent for that number on every prospect, adds a suppression, and stops every enrolment of every prospect with that number (`StoppedByOptOut`), in one save.
- A hard bounce, a complaint, or Twilio error 21610 does the same for that address or number (a hard bounce also marks the contact point inactive).
- A webhook for an unknown message id or an unknown sender returns the same 200 as any other; it creates no prospect and no follow-up. An unknown sender's STOP is still suppressed. **An unknown sender's ordinary message is only logged (not stored): `message.prospect_id` is required.**
- Responses never contain a name, number or address.
