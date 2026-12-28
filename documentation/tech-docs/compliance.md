# Compliance: what the product enforces and what is not done

**Status: describes the behaviour written in code (read from `Services.Core/AGENTS.md`, `Integrations.Messaging` and the unsubscribe flow). It has run only on the in-memory test provider. None of this is legal advice and none of it has had a legal review.**

## What the product enforces

### Consent (decision D4)
- A `consent_record` exists **per contact point and per channel** (SMS, email): status, how obtained, who captured it, when, and the **wording shown** (required, up to 4,000 characters).
- No text and no email without a granted, un-withdrawn consent record for that exact contact point and channel. A `Pending` record counts as no consent.
- A grant and its withdrawal are the same row (`WithdrawnTimestamp`, status, reason); nothing is deleted or overwritten, and a new grant after a withdrawal is a new row.
- The consent timestamp is when it was **recorded**; it cannot be back-dated. The real date goes in the evidence reference.
- Consent cannot be recorded for a do-not-contact prospect, a suppressed value, an inactive point, SMS on a practice line, or a channel that does not match the point.
- Every email needs consent: the gate treats all email as marketing. This is stricter than the law may require and is a question for counsel.

### The single gate (`CanContact`)
Checked in this order; the first failure is the reason. It is asked when a message is queued **and again just before it is sent**.

1. Channel is SMS or email (calls are logged as activities, never sent).
2. Stage is not `DoNotContact`.
3. A contact point of the right type exists and is active.
4. SMS is never sent to a `Practice`-kind point.
5. The value is not suppressed (suppression beats consent).
6. Consent granted and not withdrawn for that point and channel.
7. SMS only: the prospect's time zone is known and local time is 08:00 to 20:59.

### Quiet hours
- Texts only, in the **recipient's** time zone, using the tz database so daylight saving is handled. 21:00 itself is quiet (stricter than the TCPA's window, deliberately).
- A prospect whose state spans zones (TX, FL, TN, IN, KY and others) has a null time zone, and **SMS is withheld** until one is set. Email is not subject to quiet hours.
- A step outside its own send window or in quiet hours is only "not now": no message row, the due time moves.

### Suppression
- One global list keyed by (type, normalised value), not by prospect. Admin only. Reasons: Manual, OptOut, Unsubscribed, Complaint; Bounced is the system's.
- Moving a prospect to `DoNotContact` suppresses every contact point they have.

### STOP and unsubscribe
- Inbound keywords STOP, UNSUBSCRIBE, CANCEL, END, QUIT, STOPALL as the whole message (case-insensitive, trailing punctuation ignored). START and HELP are not handled.
- One save withdraws SMS consent for that number on **every** prospect that has it, adds a suppression and stops every enrolment on that number (`StoppedByOptOut`).
- A hard bounce, a complaint or Twilio error 21610 does the same for that address or number.
- Every email carries a one-click link `{Messaging:PublicBaseUrl}/unsubscribe/{token}` (the token names one contact point and cannot be used for anything else) and `List-Unsubscribe` headers. The GET page changes nothing; the button, and the RFC 8058 one-click POST, do. The answer is the same for a good, bad or repeated token.
- Every text ends "Reply STOP to opt out." unless the body already says STOP.

### Kill switches
- `Messaging:SmsEnabled` and `Messaging:EmailEnabled`: separate, **false by default**, only the word `true` switches one on, read at start-up. Off means the log-only sender: the message is recorded as sent with provider `LogOnly` and nothing leaves the system.
- A switch that is on while its provider is not configured fails every message (`NotConfigured`) instead of falling back to log-only.
- `Hirehub:Enabled` (default false) keeps hand-offs queued. `RecurringJobs:Enabled=false` stops the dispatch timer.
- The website shows the switches' state read-only. They are never changed from the website.

### Other
- Email is composed only with a postal address and a signed unsubscribe link; otherwise the message is recorded as `Failed`.
- Contact details are only those entered or given by the prospect. Nothing is scraped or invented, and a practice line is never texted.
- Webhooks verify the provider's signature and are rate limited; responses never contain a name, number or address.

## What is not done (gaps)

| Gap | Why it matters |
|---|---|
| **US A2P 10DLC registration** (brand and campaign) | Required before any real US text. The proof of concept does not register. Until then, SMS must stay off. |
| **Legal review** of consent wording, the quiet-hours choice, the "all email needs consent" rule and the healthcare-recruiting context | None has happened. TCPA, CAN-SPAM and state rules (some states are stricter) are unreviewed. |
| Webhook signature schemes | Written from general knowledge of Twilio and SNS; the Twilio check was compared with one documented example. Not checked against the providers' current docs or a live callback. |
| SES account state | The account must be out of the sandbox with a verified sender; unverified. |
| Data retention and deletion | No policy and no deletion feature for a prospect or their history. |
| User and team management | No write endpoints; users are created by `seed-first-admin` or the demo seed. |
| Inbound message from an unknown sender | Only logged, not stored (`message.prospect_id` is required). An unknown sender's STOP is still suppressed. |
| Separate "transactional" email route | Does not exist by design; every email needs consent. |

Detail of the senders and webhooks: [`messaging.md`](messaging.md).
