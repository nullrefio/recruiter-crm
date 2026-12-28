# AGENTS.md

## What this is

`src/` holds **Nullref.RecruiterCrm**, a recruiter CRM: recruiters source clinicians (from NpiData), keep
a contact record with consent, run text and email sequences, log every contact and hand interested
prospects to HireHub as candidates. It is a proof of concept, not a live
service, and by default **sends no real messages**: every outbound message goes to a log-only sender
until a real provider is switched on.

**The governing reference is `C:\code\standards.md`.** This file does not repeat it; it records how this
repo applies it and, under
[Where this deliberately deviates from standards.md](#where-this-deliberately-deviates-from-standardsmd),
every place it departs on purpose. **Anything else that differs from standards.md is a mistake, not a
decision.** Where an earlier decision and the standard disagree, the standard wins and the conflict is recorded here.

The layout copies the reference app's `src` folder (single-tenant, `Nullref.*` packages), project for project,
with its product name replaced by `RecruiterCrm`. Copy the pattern, not the package: use the `Nullref.*`
libraries only.

"Step N" in these `AGENTS.md` files and in code comments is the order the features were built in. That work is finished and its
plan has been removed.

## Projects

| Project | Role |
|---|---|
| `Nullref.RecruiterCrm.Domain.Types` | No dependencies: 15 `...Constants` enums (`ProspectStageConstants`, `ChannelConstants`, `ConsentStatusConstants`, ...), `PermissionCategories` and `DatabaseConstantValues.CollationName`. `global using Nullref.RecruiterCrm.Domain.Types;` is in every project's `GlobalUsings.cs` |
| `Nullref.RecruiterCrm.Infrastructure` | Cross-cutting, no EF dependency: `ConfigurationProviders/ConfigurationExtensions.StandardConfig`, `ModelMaxLengthValues`, `JwtSettings`, `PasswordHasher`, `PasswordPolicy`, `AutoTrimAttribute`, `ValidatableObjectExtensions`, `HtmlUtilityExtensions`, `MergeFields` (step 8), `MessagingSettings`, `SendWindow`, `UnsubscribeToken` (step 9) |
| `Nullref.RecruiterCrm.Infrastructure.Tests` | Unit tests for it (xunit, no database) |
| `Nullref.RecruiterCrm.DataStorage` | EF Core data layer: entities in `Entity/`, mappings in `Configuration/`, `DataContext.cs`, `DataContextExtensions.UseRecruiterCrmNpgsql`, `SCHEMA.md`. 16 tables |
| `Nullref.RecruiterCrm.DataStorage.Migrations` | `DataMigrationContext` (history table `__ef_migration`), the design-time factory, the migrations (`InitialCreate`, **hand-written**) and the runner (`Program`: `Database.Migrate()`) |
| `Nullref.RecruiterCrm.Integrations.Messaging` | `IMessageSender` + log-only (default), Twilio (`HttpClient`) and email (`IEmailTransport`: SES v2 with SigV4 over `HttpClient`) senders, `MessagingInstaller`; inbound webhook verifiers and parsers (`Webhooks/`, step 10, uncompiled). References Infrastructure only. **Twilio and SES have never been run against the providers** |
| `Nullref.RecruiterCrm.Integrations.Messaging.Tests` | Unit tests for it (xunit; HTTP goes to a stub handler, no network) |
| `Nullref.RecruiterCrm.Integrations.Hirehub` | Hand-off of a prospect to HireHub as a candidate, adapted from the reference app: gateway, sync of the `handoff` queue, installer. References DataStorage. **Never run against HireHub** |
| `Nullref.RecruiterCrm.DataStorage.Services.Core` | Feature-sliced service layer (`Features/<Feature>/{Models,Services,Utilities}`), `ServiceBase`/`IServiceConfiguration`, resolvers, `RecurringJobs/`. The CQRS source generator runs here. Built so far: `Auth`, `Authorization`, `Setup` (step 4), `Sourcing` (step 5), `Prospect`, `ContactPoint`, `Consent`, `Suppression`, `ContactGate` (step 6), `Activity`, `FollowUpTask` (step 7), `MessageTemplate`, `Sequence`, `Enrollment` (step 8), `Message`, `SequenceDispatch`, `RecurringJobs` (step 9), `Inbound`, `Unsubscribe` (step 10), `Handoff` (step 11), `User` and `Team` (read-only lists, step 13a) |
| `Nullref.RecruiterCrm.DataStorage.Services.Core.Tests` | Unit tests for the service layer (in-memory `DataContext` seeded by its own cast, fake gateway and sender; `Features/MockData` tests the seeder) |
| `Nullref.RecruiterCrm.MockData` | `MockDataSeeder`: the demo dataset (in-memory `Build`, `Seed` to a DB). A **class library** only; step 14, not compiled |
| `Nullref.RecruiterCrm.MockData.TestHarness` | The console app (`OutputType=Exe`) that runs `MockDataSeeder` against a real PostgreSQL database |
| `Nullref.RecruiterCrm.WebsiteApi` | REST API (ASP.NET Core, v1, Swagger, MediatR) on port **6270**, including the webhook endpoints |
| `Nullref.RecruiterCrm.WebsiteApi.Tests` | Controller integration tests, a DI smoke test over the real `Startup`, `ApiSpecTest` |
| `Nullref.RecruiterCrm.WebsiteApi.ValidatorTests` | Convention (reflection) tests, standards.md §25 |
| `Nullref.RecruiterCrm.Website` | React 18 + Vite + TanStack Query on port **5714**. An npm project, **not** in the `.slnx` (written; `npm run verify` green in a scratch copy, never run against the live API). See its `AGENTS.md` |

Dependency order: Domain.Types <- Infrastructure <- DataStorage <- Integrations.Hirehub <- Services.Core <- WebsiteApi,
plus Infrastructure <- Integrations.Messaging <- Services.Core, Migrations <- DataStorage + Infrastructure,
MockData <- DataStorage + Infrastructure, MockData.TestHarness <- MockData + DataStorage + Infrastructure.
Infrastructure references Domain.Types, so every project sees it.

`RecruiterCrm.slnx` holds the **15 .NET projects**. There is no `Integrations.Hirehub.Tests` project (none was planned); the step 11 tests are in `Services.Core.Tests` (`Features/Handoff`) because the sync needs its in-memory `DataContext`. Every non-test project declares
`InternalsVisibleTo $(AssemblyName).Tests`.

Pins: `global.json` fixes the SDK (10.0.100, `rollForward: latestFeature`). `Directory.Packages.props` is
Central Package Management with every internal package on an exact version (`Nullref.*` 2026.922.700,
copied from the reference app so the two repos stay consistent). MediatR stays on **11.x** because the CQRS
generator emits the 11.x handler shape. `Nullref.HireHub.IntegrationApi.ApiClient` and `Nullref.NpiData.ApiClient` are
pinned at 2026.1227.2135 (`Services.Core` has referenced the NpiData one since step 5). The Docuparse and GeoLocation
packages the reference app pins are deliberately not carried over. The root `.gitattributes` makes
everything CRLF except `*.sh`, `*.yml`/`*.yaml`, `*.tf`, `Dockerfile*`, `*.conf` and `.env.example`, which are LF.

Since 2026-12-27 every `Nullref.*` package comes from https://nuget.nullref.io, and `nuget.config` has no local folder feed.
A new NpiData filter adds a `ProviderGetAsync` parameter, so `NpiDataGateway` stops compiling until it passes it.

Ports: API `6270` (`WebsiteApi/Properties/launchSettings.json`), website `5714`.

## Commands

```
dotnet build RecruiterCrm.slnx                          # build everything
dotnet test RecruiterCrm.slnx                           # run the test projects
dotnet run --project Nullref.RecruiterCrm.WebsiteApi    # API at http://localhost:6270
dotnet run --project Nullref.RecruiterCrm.DataStorage.Migrations  # apply migrations to the `crm` database
dotnet run --project Nullref.RecruiterCrm.MockData.TestHarness    # seed a real PostgreSQL DB (step 14; DESTRUCTIVE)
```

Adding a migration: see `Nullref.RecruiterCrm.DataStorage.Migrations/AGENTS.md`. Always name the context
(`--context DataMigrationContext`).

The local database is named **`crm`**. No connection string with a password is committed; supply
`ConnectionStrings__Default` (environment variable) or a git-ignored `appsettings.development.json`.

## Searching this repo

**Never search inside any `node_modules` folder.** It is vendored dependency code and floods results.
Exclude it from every search.

## Conventions in brief

Full rules are in `C:\code\standards.md`; the ones most often missed:

- Classic constructors (no primary constructors on injected classes), file-scoped namespaces, Allman
  braces, `_camelCase` fields, accessibility modifiers everywhere (IDE0040 is an error).
- Enums live in Domain.Types, end in `Constants`, are `int`-backed with explicit values never reused,
  and start with `Unknown = 0` (see the deviations note below: the reference app does not do this, this repo does).
- Entities: `[PrimaryKeyExtended(clustered: false)] Guid Id { get; internal set; }`, nested
  `MaxLengthValues`, `[Required]` on every non-nullable value type, `[Indexed]` for indexes, relationships
  only in `Configuration/`.
- Line endings: CRLF for text files (the `.gitattributes` enforces it on commit), LF for `*.sh`/`*.yml`.
- Services never throw from integrations; nothing sends a message except through `CanContact`
 .

## Where this deliberately deviates from standards.md

- **Unique composite indexes are fluent `HasIndex(...).IsUnique()` in `Configuration/`, with a comment, not
  `[Indexed(name, columnIndex, isUnique: true)]` attributes** (standards §3 says attributes). Reason:
  `Nullref.EFCore.Extensions` 2026.922.700's named constructor drops `isUnique`, so the attribute form builds a
  non-unique index without complaint, and for `message (provider_name, provider_message_id)` or
  `contact_point (prospect_id, type, value)` that is a silent data-integrity bug. Same call the reference app makes.
  Do not move them to attributes until the package is fixed and a migration shows `unique: true`.
- **Inserts use `_context.X.Add(...)`, not `DbSet.AddItem(...)`** (standards §12 shows `AddItem`). No reference repo calls
  it and its signature could not be confirmed without a compiler; the reference app uses `Add`. Do not change this without a build.
- **No `ReadSecondary()`** in reads: standards §11 says "on platforms with a read replica" and this one has none.
- **No `__DataMigration` DbSet / `DataMigration` entity** (standards §5 shows `DbSet<Migration> __DataMigration`).
  Not present in any reference repo or in the package, so there is no type to copy; see the Migrations project's
  `AGENTS.md`. Add it with the first C# data migration.

Where this repo differs from **the reference app** but follows the standard (do not "fix" these back):

- **Enums carry `Unknown = 0`.** The reference app has none because its enums were stored before the rule; this repo has
  no such history.
- **The token has no role claim** (the reference app's does). Standards §21: roles and permissions come from the database.
- **`PermissionConstants` and a `[HasPermission]` attribute exist** (standards §21); the reference app has neither (it checks
  seat roles in services). The role-to-permission table is in `Services.Core/AGENTS.md`.
- **`TokenService` takes `IDateService`** and stamps `nbf`/`exp` from it (the reference app uses `DateTime.UtcNow`), so tests control the clock.
- **`IServiceConfiguration`, `ServiceConfiguration`, `ServiceBase` and `UserContextModel` are separate files**, as the
  standard's layout shows (the reference app: one `ServiceBase.cs`).
- **Entity strings default to `string.Empty`** (standards §3); the reference app leaves them uninitialised.
- **`CanContact` has two overloads** (prospect + channel; prospect + contact point + channel) sharing one evaluator; The design names
  one. The second exists because the dispatcher must ask about the exact point a queued message is addressed to.
- **Paged reads call `ToPagedModel()` with no count cacher**, as the standard shows; the reference app passes `GetQueryCountCache`
  for large tables. Add one when a list is measured to need it.
- **No `PropertyJson` yet:** there are no jsonb columns.
- **Step 9: `RecurringJobBase` is a minimal substitute** (a `BackgroundService` with a `PeriodicTimer` in WebsiteApi, a base class in Services.Core that gives each run its own DI scope, one run at a time, and never throws).
  The design names a `RecurringJobBase` copied from the reference app; that code was not available. Replace it only with a build in front of you.
- **Step 9: the delivery path saves twice** (a `Queued` message row and the enrolment lease before the provider call, the result after). Standards want one `SaveChangesAsync`; this is deliberate
  so a crash mid-send leaves evidence and the next run never sends the step again. Do not merge the saves.
- **Step 9: a kill switch that is off means the log-only sender, not "nothing happens".** The message row is written (`Sent`, provider `LogOnly`) and the sequence moves on; this is what the outbox viewer shows. An
  email still needs an unsubscribe link and a postal address configured to be composed at all, even when logged.
- **Step 9: messaging classes are registered by an `IServiceInstaller`** (`MessagingInstaller`), not `[ScopedLifetime]`: the selector names the concrete senders and the attribute registers interfaces only.
- **Enrollment removal is recorded as `Completed` with a reason** and sequences are frozen once used (step 8): see `Services.Core/AGENTS.md`.

## Known gaps / verification status

**Status as of 2026-10-24.** The owner reports that the .NET solution now builds (their compile fixes are in the commit `update`) and that the
website's `npm run verify` passed in a scratch copy. **Everything else is unverified**: no one has reported `dotnet test` results, the migration
being applied to PostgreSQL, the API running, or any real provider or companion service being called. There was no .NET SDK in the sessions
that wrote the code, so the points below were written before the first build and are kept as the checklist of what to confirm:

- A passing `dotnet build` is **reported met by the owner**, after their fixes (commit `update`); it was not seen by the
  authors. Every project file, `GlobalUsings.cs` and stub was written by copying the reference app and checking names by eye.
- **The initial migration is hand-written.** `InitialCreate` and `DataMigrationContextModelSnapshot` were written
  by hand (and the entities, configurations, `DataContext` and `SCHEMA.md` generated from one scratch description).
  Once an SDK exists, verify or regenerate with `dotnet ef migrations add Check -p . -s . --context DataMigrationContext`
  (its `Up()` must be empty), as described in `Nullref.RecruiterCrm.DataStorage.Migrations/AGENTS.md`. Never applied
  to PostgreSQL.
- `GlobalUsings.cs` files name only namespaces that exist. `...MockData` and `...Integrations.Hirehub.Models/Utilities`
  were added by step 11 (MockData's was rewritten in step 14). `...Services.Core.Resolvers` is now present (step 4).
- `MockData.TestHarness` is the real seeder console app since step 14 (written, not compiled; destructive). The migration runner is real.
  `WebsiteApi` is the real host since step 12 (written, not compiled); see its `AGENTS.md` for routes, the `seed-first-admin` command and deviations.
- **Step 13 deviations from the standard (recorded, do not fix back):** convention tests use hand-rolled reflection (`Nullref.Common.FluentReflection` is not available locally); the controller ITs sign in through the real login and have no fake auth handler; route literals in the ITs are the tests' own and are checked against the live routes; `Website/openapi.json` was **not generated** when step 13 was written and `ApiSpecTest` fails in Release until it is (the file has since been generated by the owner's run; see the Steps 15 and 16 note below). Details: `Nullref.RecruiterCrm.WebsiteApi.Tests/AGENTS.md` and `...ValidatorTests/AGENTS.md`.
- **Tests exist for steps 4 onward** (Infrastructure.Tests, Services.Core.Tests, Integrations.Messaging.Tests and, since step 13, WebsiteApi.Tests and WebsiteApi.ValidatorTests) and have never been run. A failing test
  after the first build may be a test mistake as easily as a service bug.
- **Step 9's Twilio and SES senders are unexercised.** They are real request-building and response-parsing code behind the kill switches (off by default), tested against stubs only; the SigV4 signer's one
  test vector was recalled from memory. Per-project detail: `Nullref.RecruiterCrm.Integrations.Messaging/AGENTS.md`.
- **2026-10-25 E2E run:** the Playwright suite was run against the live API for the first time (149 pass, 9 data-dependent skips) and the findings were fixed; see the Website `AGENTS.md`. Six .NET service tests were already failing and are untouched. Open question: Viewer sees no prospects at all.
- **Steps 15 and 16 (Website):** typed from the generated `openapi.json`; verified by `npm run verify` and since 2026-10-25 by Playwright (typecheck, lint, 188 Vitest tests, build). The Playwright specs were never run. `openapi.json` now exists, so the Step 13 note that it is not generated is out of date. Details and gaps: `Nullref.RecruiterCrm.Website/AGENTS.md`.
- **Step 18 (deploy and documentation):** the deploy files (Dockerfiles, compose, nginx, `.env.example`, `deploy.bat`; now in the git-ignored `../deploy-private/`) were written by reading the reference app's versions and **never built or run**. `../documentation/index.html` (feature tour) was never opened in a browser. Both kill switches and `Hirehub__Enabled` are off in the deploy files. Details: `../deploy-private/README.md` (local only).
- **Step 17:** nothing built. The "new jobs near you" merge field is planned and the "assignment ending" trigger is blocked: `../documentation/tech-docs/phase4-extras.md`.
- A2P 10DLC registration, TCPA legal review of consent wording, and every real-provider path are not done
  (`../documentation/tech-docs/messaging.md`).

## Progress

See the root [`../AGENTS.md`](../AGENTS.md) "Progress" section.

## When you change something

Update the `AGENTS.md` of the project you touched, and this file if a dependency, command, convention or
known gap changed, in the same commit. Fix stale statements in place rather than appending a
contradiction. Record any deliberate departure from `standards.md` under the deviations heading with a
"do not fix this back" reason.

**Registration package quirk:** lifetime-attributed classes are registered twice by `Nullref.Common.DependencyInjection`; see
`Nullref.RecruiterCrm.WebsiteApi/AGENTS.md` before resolving an `IEnumerable<>` of services.
