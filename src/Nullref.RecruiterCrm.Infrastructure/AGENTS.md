# AGENTS.md

## What this is

Cross-cutting helpers with **no EF, DI or database dependency**; the only project reference is
`Domain.Types`, which it passes on.

## Layout

```
ConfigurationProviders/ConfigurationExtensions.cs   StandardConfig(args): the one configuration source order
ModelMaxLengthValues.cs                             UnboundedText (= int.MaxValue) for model strings fed from text columns
JwtSettings.cs                                      Issuer, Audience, SigningKey, ExpirationDays (bound from the `Jwt` section)
PasswordHasher.cs                                   PBKDF2-HMAC-SHA256, 210,000 iterations, 16-byte salt, `iterations.salt.hash`
PasswordPolicy.cs                                   new-password rules (10-200 chars, a letter and a digit)
AutoTrimAttribute.cs                                marks model strings trimmed by Validate()
ValidatableObjectExtensions.cs                      Validate<T>(): DataAnnotations + IValidatableObject, AutoTrim, rejects default dates and Guid.Empty
HtmlUtilityExtensions.cs                            HtmlSanitize (used by ValidateString)
PhoneNumberNormalizer.cs                            any written phone number -> E.164 (`+14045550100`) or null; NANP rules; extensions dropped
UsTimeZones.cs                                      two-letter state -> IANA zone, only for single-zone states (else null); IsKnown(zoneId)
EmailAddressNormalizer.cs                           trimmed lower-case email, or null when not plausibly an address (not RFC 5322)
ContactValueNormalizer.cs                           one entry point: (ContactPointTypeConstants, text) -> normalised value; used by contact points, consent and suppression
QuietHours.cs                                       Check(zoneId, utcNow): Allowed (08:00 to 20:59 local), Quiet, or ZoneUnknown; NodaTime tz database
MergeFields.cs                                      the template merge-field language: `{{first_name}}` tokens, the known-field list (All), Analyze/Problems (unknown fields, stray braces, email-only fields in a text), Render/RenderSingleLine with fallbacks
LocalDay.cs                                         BoundsUtc(zoneId, utcNow): the UTC start and end of the local calendar day (unknown zone = UTC); "due today" / "overdue"
MessagingSettings.cs                                the `Messaging` section: the D9 kill switches (SmsEnabled, EmailEnabled; strict "true", default off), PublicBaseUrl, UnsubscribeSigningKey, PostalAddress, dispatch interval/batch, Twilio and Email (SES) settings. FromConfiguration(IConfiguration) never throws
SendWindow.cs                                       IsOpen / NextOpen(zoneId, startHour, endHour, utcNow): a sequence step's local-hour send window (end exclusive; unknown zone = UTC; invalid range = always open)
UnsubscribeToken.cs                                 Create / TryVerify / BuildUrl: the HMAC-signed token in an email's unsubscribe link (names a contact point; no expiry; constant-time compare)
GlobalUsings.cs
```

The first group are copies of the reference app's with the namespace renamed (comments reworded where they named the reference app
types); the normaliser and the zone map are new. `SecureToken` is **not** copied: there are no emailed one-time tokens in this system yet. The messaging settings,
send window and unsubscribe token arrived in step 9. `ModelMaxLengthValues.PersonName` (201) is the length of a "first last" display name.

## Tests

`Nullref.RecruiterCrm.Infrastructure.Tests` (pure functions, no database).

## Known gaps / verification status

- **Nothing here has been compiled, restored or run** (no .NET SDK was available).
- Step 10 added `OptOutKeywords` (STOP, UNSUBSCRIBE, CANCEL, END, QUIT, STOPALL: a superset of Twilio's list; START/HELP are not handled) and to `MessagingSettings`: `Twilio.InboundUrl`, `Email.SnsTopicArn`, `WebhookRateLimitPerMinute` (120), `UnsubscribeRateLimitPerMinute` (30). Uncompiled.
- Step 11 added `HirehubSettings` (off by default; `IsConfigured`, clamped batch size, interval, attempts and retry delay). Uncompiled.
