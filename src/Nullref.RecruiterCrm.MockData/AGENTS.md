# AGENTS.md

## What this is

`MockDataSeeder`: the demo dataset. A **class library** only: no `OutputType`, no `appsettings*.json`, no `Main`
(the console app is `Nullref.RecruiterCrm.MockData.TestHarness`). References DataStorage and Infrastructure only. It must **never**
be called from API startup.

Two layers:

- `MockDataSeeder.Build(options)` builds the whole dataset **in memory** (`MockDataSet`), no database. Deterministic: the same options
  and the same `MockDataOptions.UtcNow` give the same data and the same ids.
- `MockDataSeeder.Seed(context, options, logger, ct)` builds and persists (optionally purging first). Used by the harness and the tests.

## Dataset

- 5 brands, 2 teams (Physician Search Team, Nursing and Allied Team), 12 users, 8 templates, 3 sequences (9 steps, SMS and email),
  12 saved searches, 5 standalone suppressions (3 phones, 2 emails).
- 1,000 prospects: 15 hand-written **showcase** prospects (S1-S15) plus 985 random ones (`DefaultProspectCount`). Stage weights:
  New 22, Contacted 28, Engaged 15, Interested 10, HandedOff 5, NotInterested 10, DNC 5.
- About 90 days of messages, activities, follow-ups, enrolments, consents, suppressions and a few handoffs, all relative to
  `MockDataOptions.UtcNow` (default: now). `smallTest: true` builds a minimal fixture (few prospects, the showcases) for fast tests.
- Every phone is `+1AAA55501xx` (the reserved 555-01xx range), every email is `@example.com`, every NPI is `Luhn-valid, 80840 prefix`
  (`SyntheticNpi`; showcase NPIs `Create(90_000_000 + n)`, random `Create(20_000_000 + index*7)`). These NPIs are synthetic and may
  coincide with a real provider's.
- Outbox provider is `LogOnly`; nothing is ever sent.

## Demo logins

All users share one password, `MockDataOptions.DemoPassword` = `Demo-password-1` (policy-compliant; printed by the harness).
Hashed once with `PasswordHasher.Hash`. Emails are unique and lower case.

| Email | Role | Team |
|---|---|---|
| morgan.hale@example.com | Admin | none |
| dana.whitfield@example.com | TeamLead | Physician Search Team |
| priya.raman@example.com, tyler.brooks@example.com, elena.vasquez@example.com, jordan.lee@example.com | Recruiter | Physician Search Team |
| marcus.bell@example.com | TeamLead | Nursing and Allied Team |
| aisha.johnson@example.com, ben.kowalski@example.com, chloe.nguyen@example.com, sam.patel@example.com | Recruiter | Nursing and Allied Team |
| riley.chen@example.com | Viewer | Physician Search Team |

## Showcase prospects (what each one demonstrates)

S1 clean SMS exercise (phone, granted SMS consent, no history that blocks): post a STOP webhook to `+1AAA55501xx` of S1. S2 clean email
exercise (granted email consent): the harness prints an unsubscribe URL built with `UnsubscribeToken.Create(Messaging:UnsubscribeSigningKey,
contactPointId)`. S3 no consent, enrolled (blocked: no consent). S4 suppressed, NotInterested. S5 practice line only (SMS refused). S6 unknown
time zone (refused). S7 STOP history. S8 DNC. S9 and S10 replied today. S11 paused, overdue and due-today follow-ups. S12 due now (outbox).
S13 handed off, Synced. S14 handed off, Failed. S15 hard bounce.

## Layout

```
GlobalUsings.cs
MockDataOptions.cs                     options + demo constants (password, base URL, signing key)
MockDataSet.cs                         the built dataset (lists, All* enumerables)
MockDataSeeder.cs                      Build, reference data, saved searches, standalone suppressions, summary
MockDataSeeder.Content.cs              names, brands, users, cities, templates, sequences, reply/call/note texts
MockDataSeeder.Types.cs                Draft, enums, StepInfo, PhoneAllocator, EmailAllocator, BuildContext
MockDataSeeder.Drafts.cs               RandomDraft, showcase drafts
MockDataSeeder.ProspectBuilder*.cs     per-prospect simulation: contacts, consent, gate, enrolments, events, calls, handoff, follow-ups
MockDataSeeder.Persist.cs              Seed, Persist (audit off + IAuditableEntity.Reset), Purge
MockMessageText.cs                     mirror of MessageComposer (Services.Core is not referenced)
SeededRandom.cs, SyntheticNpi.cs, MockIds.cs
```

## Conventions and deviations (do not fix back)

- **MockData does not reference Services.Core.** `MockMessageText` mirrors `MessageComposer`; a Services.Core test compares them. Change both together.
- The builder simulates the real pipeline (gate order: DNC stage, per contact point inactive / practice-for-SMS / suppressed / consent, then SMS
  quiet hours 8-21 local; a quiet-hours result defers and never blocks). A test replays every sent message through the real gate.
- Delivered / Failed statuses are simulated on older `LogOnly` messages (the real provider reports none).
- Ids are deterministic (SHA256 of `kind|key`), set by reflection (`MockIds.WithId`) because `Id` has an internal setter.
- Audit fields are stamped by `IAuditableEntity.Reset` with user `mock-data`; `SetAuditFieldsOnSaveEnabled` is off while seeding.
- Purge uses `ExecuteDeleteAsync` (child to parent) on relational providers, `RemoveRange` on InMemory.
- Idempotence is by deterministic id only (existing ids are skipped). Foreign rows that collide on a unique key make the save fail.
- Never run against a database you care about. The harness asks for the database name before purging.

## Known gaps / verification status

- **Not compiled, restored or run** (no .NET SDK was available). Counts above are hand-computed, not measured. Unverified spots: the
  `SetAuditFieldsOnSaveEnabled` / `IAuditableEntity.Reset` usage (checked against package strings only), the InMemory purge path, PostgreSQL
  delete order, tuple and collection-expression overload resolution, and tests whose expectations depend on random draws (for example reason
  coverage in the 250-prospect test). Expect a few compile fixes on the first build.
