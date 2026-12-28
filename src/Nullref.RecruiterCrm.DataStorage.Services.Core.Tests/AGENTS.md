# AGENTS.md

## What this is

Unit tests for the service layer: an in-memory `DataContext` per test, a real `ServiceConfiguration`, hand-written
fakes (`TestDoubles.cs`, from step 5) for the NpiData gateway and the message sender. Tests were added with each feature.

## Layout

```
TestBase.cs                          fresh InMemory DataContext, ServiceConfiguration, the cast of users, Add* helpers, SignInAs/SignOut
Features/Auth/Services/              AuthServiceTests, TokenServiceTests
Features/Authorization/Services/     AccessServiceTests (row scope per role), RolePermissionsTests (pure)
Features/Setup/Services/             SetupServiceTests (needs an empty database: seedCast: false)
Features/Sourcing/Services/          SourcingServiceTests, SavedSearchServiceTests (FakeNpiDataGateway), NpiDataGatewayTests
Features/ContactGate/Services/       ContactGateServiceTests: every gate rule, one test per reason (consent, withdrawal, suppression, practice line, quiet hours in the recipient's zone, null zone, email vs quiet hours, named contact point)
Features/Prospect/Services/          ProspectServiceTests: scope per role, create/update, owner rules, stage rules incl. DoNotContact suppression, reassign, contactability
Features/ContactPoint/Services/      ContactPointServiceTests: normalisation, primary handling, duplicates, scope
Features/Consent/Services/           ConsentServiceTests: record refusals, withdrawal keeps the row, scope
Features/Suppression/Services/       SuppressionServiceTests: Admin only, normalisation, duplicates, delete
Features/User/Services/              UserServiceTests (step 13a): scope per role, no-team caller sees only themselves, filters, inactive users, no password hash
Features/MockData/Services/          MockDataSeederBuildTests (in-memory dataset: counts, determinism, reserved ranges, gate invariants), MockDataSeederPersistTests (persist, purge, idempotence, real ContactGateService), MockDataHelpersTests (step 14)
Features/Team/Services/              TeamServiceTests (step 13a): scope per role, lead name, active member count
Features/Activity/Services/          ActivityServiceTests (log rules, timeline order and names, correct a note, scope), MessageActivityTests (the message -> activity mapping)
Features/MessageTemplate/Services/   MessageTemplateServiceTests: merge-field validation at save, channel rules, name/brand rules, switch-off guard, preview
Features/Sequence/Services/          SequenceServiceTests: step validation (template, channel, windows), frozen-when-used, owner/admin, list counts
Features/Enrollment/Services/        EnrollmentServiceTests: eligibility per stage, per-prospect results, duplicates, pause/resume/remove, scope
Features/FollowUpTask/Services/      FollowUpTaskServiceTests: create/assign rules, open/due today/overdue/done in the caller's zone, scope, summary, complete/reopen
Features/Inbound/Services/           InboundTestBase (settings, signed Twilio models, SES/SNS helpers, seed helpers), TwilioReplyWebhookTests, DeliveryStatusWebhookTests, SesWebhookTests, OptOutServiceTests, DeliveryStatusRulesTests (pure)
Features/Handoff/Services/             HandoffServiceTests, HirehubHandoffSyncServiceTests (fake gateway: success, repeat push, off, failure recorded, retry delay, attempt limit, fatal stops the run, batching)
Features/Handoff/Utilities/            ProspectExtensionsTests (which email/phone, the candidate payload, HirehubText, HirehubExternalId, the fatal-code rule)
Features/Unsubscribe/Services/       UnsubscribeServiceTests (one-click, same answer for any bad token, idempotent, scope)
Features/Message/Services/           MessageComposerTests (pure), MessageDeliveryServiceTests, MessageServiceTests (outbox scope), MessagingStatusServiceTests, NoCodePathSendsWithoutTheGateTests (reflection: only the delivery service takes a sender)
Features/SequenceDispatch/Services/  SequenceDispatchServiceTests: kill switches, consent, suppression, quiet hours per zone, send windows, idempotence, retries and pause, crash recovery, email footer
RecurringJobs/                       RecurringJobBaseTests, SequenceDispatchJobTests
MessagingTestBase.cs                 TestBase + the real gate/delivery/dispatcher wired with three FakeMessageSenders and a MessagingSettings; AddScenario builds prospect + point + consent + one-step sequence + due enrolment
TestDoubles.cs                       FakeNpiDataGateway (canned providers, Fail switch, records every call); FakeMessageSender (records, Fail/Throw switches); FlippingContactGate (changes its answer after the first call)
GlobalUsings.cs
```

## Conventions

- Test names are `Method_Scenario_Expected`; bodies use `// Arrange` / `// Act` / `// Assert`; the subject is `_sut`.
- **`TestBase` seeds a cast, not a dataset** (it does not use `MockDataSeeder`; do not fix this back: the cast is smaller and faster):
  Team A (a team lead, recruiters A1 and A2, a viewer), Team B (recruiter B1) and an Admin with no team. All have
  password `TestBase.TestPassword`, hashed once per run because PBKDF2 at 210,000 iterations is slow. Pass
  `seedCast: false` for an empty database.
- **The clock is `TestBase.Now`** (assign it); `DateService` is built from it. Use it instead of `DateTime.UtcNow` in tests.
- `SignInAs(userId)` / `SignOut()` set the caller; never pass a caller id to a service.
- `GetService<T>(extraCtorArgs)` builds a service by reflection with the `IServiceConfiguration` first. For a service that
  takes `IAccessService`, pass `access` (a real `AccessService`) or the service itself via `GetService<AccessService>()`.
- `TestBase` also has `AddTemplate`, `AddSequence`, `AddStep` and `AddEnrollment` (step 8), `AddContactPoint`, `AddConsent` and `AddSuppression`. Their defaults are a unique, already-normalised
  phone (`+1404555NNNN`) or email, a granted un-withdrawn consent and a Manual suppression; override only what the test is about.
- The gate tests fix the clock at 17:00 UTC on 10 March 2026 (daylight saving in force: 13:00 New York, 10:00 Los Angeles) and
  move `Now` for the quiet-hours cases.
- Clear the change tracker (`context.ChangeTracker.Clear()`) after arranging rows and before acting, so the test reads
  what the query returns and not a stale tracked graph.
- Real collaborators over mocks (the token service is the real one: the test proves the token validates).

## Constructor arguments the tests pass

See the table in `../Nullref.RecruiterCrm.DataStorage.Services.Core/AGENTS.md`; keep the two in step.

## Known gaps / verification status

- **Nothing here has been compiled, restored or run** (no .NET SDK was available).
  The tests were written against the services by eye and have never executed; a failing test may be a test mistake as
  easily as a service bug.
- The in-memory provider is case-sensitive, does not enforce foreign keys, and cannot prove SQL translation. Anything that
  depends on PostgreSQL (collation, `ILike`, the partial unique index, `= ANY` with a nondeterministic collation) is
  unverified; the affected tests say so.
- The tests cover only the steps built so far (4 onward); see the step lists in the git log.
- The step 9 tests use fake senders only, and a clock fixed at 2026-01-15 15:00 UTC (10:00 New York, 07:00 Los Angeles). Crash recovery is simulated by writing the `Queued` row a dead run
  would have left; nothing here kills a process mid-send.
- The step 10 tests use fake SNS verifier/confirmer (`TestDoubles.cs`) and Twilio signatures computed with the production verifier's own `Compute`, so they cannot catch a bug common to both; the verifier's own tests carry Twilio's documented vector. Uncompiled; the clock is fixed at 2026-03-10 17:00 UTC.
- The step 11 tests use `FakeHirehubGateway` (TestDoubles.cs), which imitates HireHub's repeat-push behaviour (Unchanged for the same `SourceUpdated`). The real `HirehubGateway` and the generated client are not tested. They live here, not in a Hirehub test project, because the sync needs the in-memory `DataContext` this project builds. Uncompiled.
