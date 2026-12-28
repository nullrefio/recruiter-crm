# AGENTS.md

## What this is

`IMessageSender` and its implementations (log-only by default, Twilio for SMS, one email provider) plus the
webhook signature verifiers. Written in steps 9 and 10. References `Infrastructure` only, so it works on
plain models and never touches EF. The choice of email provider and the signature schemes are recorded in
`../../documentation/tech-docs/messaging.md`.

## Layout

```
IMessageSender.cs          IMessageSender (Name, FromAddress, Send), IMessageSenderSelector, MessageSenderSelector (kill switch off = log-only)
OutboundMessage.cs         OutboundMessage (composed, gate-cleared) and SendResult (Succeeded / ErrorCode / ErrorMessage); plain classes, not IModel
LogOnlyMessageSender.cs    the default: delivers nothing, reports success with a synthetic id; the caller writes the outbox row
MessagingInstaller.cs      IServiceInstaller (found by InstallServices): settings singleton, two named HttpClients, the senders, the selector; a bare IMessageSender is the log-only one
Twilio/                    TwilioSmsSender (REST over HttpClient, Basic auth) + internal wire models
Email/                     IEmailTransport, EmailMessageSender (checks every email passes), SesEmailTransport (SES v2 SendEmail over HttpClient), AwsSigV4 (the signer), internal SES wire models
Webhooks/                  inbound (step 10): TwilioSignatureVerifier, TwilioWebhookParser, SnsMessageVerifier + SnsUrls + SnsCertificateProvider + SnsSubscriptionConfirmer, SesNotificationParser, MimeText, WebhookEvents (plain event classes)
GlobalUsings.cs
```

Only `MessageDeliveryService` in Services.Core calls a sender, and only after the contact gate said yes. A sender never decides who may be messaged,
and never throws.

## What is real and what is not

| Piece | State |
|---|---|
| `LogOnlyMessageSender`, `MessageSenderSelector`, `EmailMessageSender` checks, `MessagingInstaller` | Real, unit-tested (uncompiled) |
| `TwilioSmsSender` | **Real code, never run against Twilio.** Written from general knowledge of the Messages resource (`POST /2010-04-01/Accounts/{sid}/Messages.json`, Basic auth, form body). Tested only against a stub HTTP handler. Needs US A2P 10DLC registration before real US traffic |
| `SesEmailTransport` | **Real code, never run against AWS.** SES v2 `POST /v2/email/outbound-emails` with a JSON body. Unverified: the `Content.Simple.Headers` list that carries `List-Unsubscribe`, the `x-amzn-ErrorType` header, and whether the account is out of the SES sandbox |
| `AwsSigV4` | **Real and unit-tested; the one test vector (AWS's "get-vanilla") was recalled from memory.** If that single test fails, check it against AWS's documentation before touching the signer |
| `TwilioSignatureVerifier` | Real and unit-tested against Twilio's documented example vector (checked once with python, not by this project's tests running). HMAC-SHA1 over the exact public URL plus the sorted form fields, constant-time compare |
| `SnsMessageVerifier`, `SnsUrls`, `SnsCertificateProvider`, `SnsSubscriptionConfirmer` | **Real code, never run against AWS.** Tested with a self-signed certificate and signatures made by the test kit. Certificate URL must be https on `sns.<region>.amazonaws.com`; signature versions 1 (SHA1) and 2 (SHA256); topic ARN checked; the certificate fetch and the SubscribeURL fetch do not follow redirects |
| `SesNotificationParser`, `MimeText` | **Real code written from memory of the SES event JSON** (`eventType` / `notificationType`: Send, Delivery, Bounce, Complaint, Reject, Received). A wrong field name shows up as an event recorded as Ignored/Unmatched, never a crash. `MimeText` is a minimal plain-text extractor (multipart, base64, quoted-printable); it is not a full MIME parser |

Any other email provider is a second `IEmailTransport` and nothing else. No NuGet package was added for either provider; both use `HttpClient`
(`Microsoft.Extensions.Http`, already pinned).

## Known gaps / verification status

- **Nothing here has been compiled, restored or run** (no .NET SDK was available).
- No real provider path has been exercised: no request has ever left a developer machine for Twilio or AWS. A wrong field name or header in either wire model
  shows up as a provider 4xx, which comes back as a failed `SendResult` (the enrolment retries, then pauses), never as a message to someone it should not reach.
- Secrets (`Messaging:Twilio:AuthToken`, `Messaging:Email:SecretAccessKey`, `Messaging:UnsubscribeSigningKey`) come from the environment. Senders never log a recipient, a body or a secret,
  and never put an exception's text in a stored error message (it can carry a URL).
- The webhook verifiers and parsers (step 10) are uncompiled. Twilio's field names (`MessageSid`, `MessageStatus`, `ErrorCode`, `From`, `To`, `Body`) and the SES event shape were written from memory. Nothing has been received from Twilio or SNS.
- The parsers return plain event classes; they do not touch the database. `Services.Core/Features/Inbound` applies them.
