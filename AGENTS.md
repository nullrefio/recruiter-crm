# AGENTS.md

## What this is

**Nullref.RecruiterCrm** — a recruiter CRM for sourcing clinicians, running outreach sequences and handing interested prospects to HireHub. A proof of concept; not a live service.

## Start here

Read order when arriving cold: `C:\code\standards.md`, then
the reference app's `src/AGENTS.md` (the reference layout this repo copies), then [`src/AGENTS.md`](src/AGENTS.md).

## Layout

```
src/             Everything that builds (.NET solution + the Website npm project).
deploy-example/  Committed Docker template (Dockerfiles, compose, nginx, .env.example, README). Never run.
deploy-private/  Local-only deploy files and deploy.bat (git-ignored, absent from a fresh clone). Never run.
documentation/   index.html (feature tour, feature language only) + tech-docs/ (sources, messaging, ecosystem, architecture,
                 compliance, api, running-locally, phase4-extras).
```

`src/` holds `RecruiterCrm.slnx` (15 .NET projects), `Directory.Packages.props`, `global.json` and one folder per
project; start at [`src/AGENTS.md`](src/AGENTS.md). The `Website` folder is the React front end, see its `AGENTS.md`.

## Known gaps / verification status

**Status as of 2026-10-24.** The owner reports the .NET solution now builds (their compile fixes are in the commit `update`) and the website's `npm run verify` passed in a scratch copy. **Everything else is unverified.** The sessions that wrote this repo had no .NET SDK, so no test, migration, API run or real-provider call has been seen. Many per-project `AGENTS.md` files still say "never compiled"; read that as "written before the first build" and confirm each against a real run. The specifics, and what to run first, are in `src/AGENTS.md`. A2P 10DLC registration and a legal review of the consent wording are not done (`documentation/tech-docs/compliance.md`).

### Verification status

| Item | Status | Evidence / what is missing |
|---|---|---|
| `dotnet build` passes on Windows | **Reported by the owner**, not seen by the authors | Owner's fixes in commit `update` |
| `dotnet test` passes on Windows | **Unverified** | Test projects exist (Infrastructure, Services.Core, Integrations.Messaging, WebsiteApi, ValidatorTests); no run has been reported. A failure may be a test mistake as easily as a bug |
| Migrations applied to PostgreSQL | **Unverified** | `InitialCreate` and the snapshot are hand-written; never applied. Verify with `dotnet ef` per the Migrations `AGENTS.md` |
| Database seeded | **Unverified** | `MockData.TestHarness` and `seed-first-admin` never run |
| `npm run verify` passes | **Verified in a scratch copy** (2026-10-24: contract check, typecheck, lint, 188 Vitest tests, build) | Not re-run in the repo folder; `npm ci` on a clean checkout untried |
| Playwright passes against the live API | **Unverified / blocked** | Specs written, never run; need the seeded DB and the running API |
| No code path can send without `CanContact`, proven by tests | **Written, unverified** | `NoCodePathSendsWithoutTheGateTests` plus gate and delivery tests exist; none has been run |
| Every `AGENTS.md` has an honest "Known gaps / verification status" incl. A2P 10DLC and unexercised real-provider paths | **Checked by grep for presence** (all 18 files have the section; A2P is stated in the root, `src/`, Services.Core, Messaging and WebsiteApi files) | Some per-project statements are stale after the owner's build and need a pass once tests have run |
| Twilio, SES, NpiData, HireHub paths exercised | **Not done** | Stubs only. A2P 10DLC registration and legal review also not done |
| Optional extras | **Not built**: merge field planned, trigger blocked | `documentation/tech-docs/phase4-extras.md` |
| Deploy files | **Written, never built or run** | `deploy-private/README.md` (local only) lists the gaps (no TLS, no health check, no backups automation) |

## Change log

The build plan is finished and was removed on 2026-12-26 (owner's request). Design decisions D1 to D10 are in
`documentation/tech-docs/messaging.md`. Each project's `AGENTS.md` says what is real and what is not. The "new jobs near
you" merge field and the "assignment ending" trigger were not built.

- 2026-12-26, at the owner's request: added the GitHub home page (`README.md`, `documentation/screenshots/`; the screenshots are the real website on fictional sample responses, not a live API, so retake them against the demo data); moved `deploy/` and `deploy.bat` to the git-ignored `deploy-private/` and added the `deploy-example/` template; removed former company and brand names (demo brands are now "Demo ..." with new short codes, so reload demo data; sibling code is called "the reference app"; the history that had the old names was squashed the same day). Checked: `dotnet build` of the solution (0 errors), 206 website tests and the typecheck pass. .NET tests, the demo data loader and both deploy setups were not run.
- 2026-12-26, at the owner's request: removed `PLAN.md` and the step references to it, and removed another company's project names (`.gitignore` entries, two `AGENTS.md` mentions).
- 2026-12-26, at the owner's request: `Nullref.*` packages now come from https://nuget.nullref.io (`src/nuget.config`); the 11 it publishes that we pin are at 2026.1226.1927, and `NodaTime` went to 3.3.4 because `ModelBases` requires it. The command/query generator and the HireHub and NpiData API clients are not on that feed, so they still come from `C:\code\nullref-nuget` at their old versions (the folder has newer builds of both clients). Checked: restore into an empty cache, build (0 errors), .NET tests. 9 tests fail, the same 9 as with the old versions.
- 2026-12-26, at the owner's request: squashed all commits into one on `main`.
- 2026-12-26, at the owner's request: rewrote `README.md` for readers who only see the GitHub page, such as employers (overview, features, design highlights, diagrams, honest status; setup collapsed). No video yet. Local links checked; not previewed on GitHub.
- 2026-12-26, at the owner's request: added `demo/`, a narrated tour video recorded from the real running app on demo data (see `demo/README.md`). First draft uses the Windows voice because the Google sign-in had expired. Owner requirement: no multi-second pauses, next scene within 1 second (measured: longest voice gap 0.8 s). This was the first real run: migration and demo seed work. FOUND, NOT FIXED: each recurring job is registered twice, so the send job runs twice and every due message goes out twice (52 messages for 26 steps; `ServiceInstallerTests.TheRecurringJobsAreRegistered` fails for this).
- 2026-12-26, at the owner's request: added `LICENSE` (PolyForm Noncommercial 1.0.0, copied unchanged from the `npi` project) and a License section in `README.md`. HireHub has no licence file.
- 2026-12-27, at the owner's request: added "Designed and built by Chris Davis" to `README.md`, then committed and pushed `README.md` and `LICENSE` (9e875d4). `AGENTS.md` and `demo/` followed in a second commit the same day, also at the owner's request.
- 2026-12-27, at the owner's request: fixed the double send (`ServiceInstallers/DuplicateRegistrations.cs`). Checked on PostgreSQL demo data: each job starts once, 26 messages for 26 due steps (was 52). 8 .NET tests still fail (were 9), all of them failing before. Not fixed: the cause in `C:\code\Nullref.Common`; two API instances can still send the same step (the lease is not a lock).
- 2026-12-27, at the owner's request: fixed `NoCodePathSendsWithoutTheGateTests.NoServicesCoreTypeExposesASenderAsAFieldOrProperty`. The product code was right: the test counted the compiler's async state machine inside `MessageDeliveryService` as a second class. Checked that another class holding a sender still fails it. 7 .NET tests still fail.
- 2026-12-27, at the owner's request: fixed the last 7 failing .NET tests; all 1,529 .NET and 206 website tests pass. Six were test mistakes. One was code: `POST saved-search/{id}/run` now takes paging in the query string (`openapi.json`, `api-schema.d.ts` regenerated; not tried against a live registry). `README.md` no longer says tests fail.
- 2026-12-27, at the owner's request: updated to `Nullref.Common.*`/`EFCore.Extensions` 2026.1227.1929 and `Nullref.Analyzers.CommandQueryGenerator` 2026.1227.2027, the latter now from nuget.nullref.io. `Nullref.Geolocation.ApiGateway.ApiClient` was also named but no project uses it, so it was not added.
- 2026-12-27, at the owner's request: cleared every known package vulnerability (`dotnet list package --vulnerable` and `npm audit` both report none). .NET: HtmlSanitizer 11.0.103; transitive pinning on, with Newtonsoft.Json 13.0.4 and System.Security.Cryptography.Pkcs / Microsoft.Bcl.Cryptography 10.0.16. Website: Vite 8, Vitest 5, jsdom 31 (needs Node 22.22.2+), React Router 7. Checked with all tests, build, lint and `demo/record.mjs --stills` against the running app.
- 2026-12-27, at the owner's request: the HireHub and NpiData API clients (2026.1227.2135) now come from nuget.nullref.io; the `C:\code\nullref-nuget` source is gone, and a restore into an empty package cache succeeded. `NodaTime` 3.3.7; `NpiDataGateway` passes NpiData's 8 new search filters as null. Not tried against a live HireHub or NpiData.
- 2026-12-28, at the owner's request: the code moved to https://github.com/nullrefio/recruiter-crm as a single new commit. The history stays in the old repository, https://github.com/nullrefio/recruitercrm, so commit ids named above exist only there.
