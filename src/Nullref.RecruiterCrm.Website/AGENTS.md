# AGENTS.md

## What this is

The React 18 + React Router 7 + Vite 8 + TanStack Query v5 front end, dev port **5714**, proxying `/api` to the
API on 6270 (`VITE_API_TARGET` overrides). TypeScript strict, ESLint 9 flat config, Prettier (singleQuote, printWidth
100). An npm project: it is **not** in `RecruiterCrm.slnx`, so a solution-wide `dotnet build` proves nothing about it.
The pattern follows the reference website that uses TanStack Query.

Run it: start the API (`dotnet run --project ../Nullref.RecruiterCrm.WebsiteApi`), then `npm install`, `npm run dev`,
open http://localhost:5714. Demo logins (after the MockData seed): `morgan.hale@example.com` (Admin),
`dana.whitfield@example.com` (TeamLead), `priya.raman@example.com` (Recruiter), `riley.chen@example.com` (Viewer);
password `Demo-password-1`. MockData is for developers: **the product UI never mentions it**.

## Scripts

| Script | What it does |
|---|---|
| `npm run verify` | `generate:check`, `typecheck`, `lint`, `test`, `build`. Run before every commit. |
| `npm run generate` | Fetch `openapi.json` from the running API, then regenerate `src/lib/api-schema.d.ts`. |
| `npm run generate:types` | Regenerate the schema from the committed `openapi.json` only. |
| `npm run generate:check` | Fails if `openapi.json` is missing or `api-schema.d.ts` is stale against it. |
| `npm test` / `npm run test:e2e` | Vitest unit and component tests / Playwright against the live API. |

## Layout

```
src/lib/          api.ts (the only fetch), api-schema.d.ts (GENERATED, never edit), api-types.ts (aliases),
                  queries.ts (queryKeys + hooks), permissions, status, quietHours, mergeFields, format, ...
src/auth/         AuthProvider: the single source of the signed-in user and token
src/components/   Shell, Logo, Guard, StatusBadge, States (Loading/Error/Empty), ConfirmDialog, Field, Footer, EcosystemStrip
src/pages/        one lazy page per route; pages/prospect/ holds the profile panels
src/routes.ts     the route table: path, label, required permission(s); drives both nav and guards
src/test/         setup and render helpers (renderApp, makeUser)
e2e/              Playwright specs and fixtures
```

Pages: the public **Home** (`/`, signed-out visitors only; the case for the product, for executives), **Today**, **Prospects**, **Prospect profile**, **Sourcing**, **Sequences** (builder), **Templates**,
**Outbox**, **Admin** (Messaging read-only, Suppression list, Roles and people), **Login**, and the public
**How it works** (`/how-it-works`, no sign-in). A signed-in user at `/` is sent to Today.

## Rules for working here

- **The client is generated from the OpenAPI contract.** `api-schema.d.ts` comes from `openapi.json`; hand-written
  types are only aliases in `api-types.ts`. `api.ts` is the only module that calls `fetch`.
- **Wire format:** camelCase JSON, enums as names, NodaTime `LocalDateTime` as `yyyy-MM-ddTHH:mm:ss`. Show those
  strings as written (`lib/format.ts`); never pass them through `new Date(string)`, which would shift them by the
  browser's time zone. Query parameters are PascalCase in the schema; the code sends camelCase and ASP.NET binds
  case-insensitively.
- **Errors:** 422 carries `errors` (all messages are listed), everything else `errorMessage`. 401 and 423 sign out
  through one event (`UNAUTHORIZED_EVENT`) handled once in `AuthProvider`. 403 is a role refusal and is shown as
  such. Pages show loading, error and empty states explicitly. **Never show stub or fallback data on error.**
- **One query key factory** (`queryKeys` in `lib/queries.ts`), nested so invalidating a prefix refreshes its
  children. Do not write ad-hoc key arrays.
- **Permissions:** the route table gates nav and routes from `GET auth/me`; controls the user lacks are hidden, and a
  403 from the server is still handled. The UI hints below mirror server rules, **the server stays the authority**:
  contact gate with quiet hours 8:00 to 21:00 in the prospect's own time zone and no texting of practice lines;
  hand-off needs an active personal email; `HandedOff` cannot be set by hand; leaving `DoNotContact` needs
  ManageSuppression; `DoNotContact` suppresses every contact point; sequence steps are frozen once used; removing an
  enrolment is recorded as Completed with a reason.
- **Confirm dialogs state the real consequence** (e.g. what stops, what cannot be undone), not "Are you sure?".
- **Accessible markup:** labelled fields (`Field`), `role="alert"` errors, dialogs with names, `jsx-a11y` is on.
  Status is never colour alone (`StatusBadge` always prints the word).
- **Every page footer** says this is a proof of concept and messages are not sent by default. The Shell shows a
  banner from `GET messaging-status`.
- **Design tokens** are CSS custom properties in `src/index.css`; dark theme is `[data-theme='dark']`, resolved in
  `index.html` before first paint.
- **Brand:** the mark is an R whose leg is a tick (recruiter plus consent). `components/Logo.tsx` draws it from the theme
  tokens; `public/` holds the standalone files (`favicon.svg`, `favicon.ico`, `apple-touch-icon.png`, `logo-mark.svg`,
  `logo.svg` for light backgrounds, `logo-dark.svg`). The standalone wordmarks are Inter SemiBold converted to outlines;
  keep the mark geometry in sync if you change it.
- **The home page** words live in `pages/homeContent.ts`. They make claims only the repo supports: no figures, no
  results, and the "Where it stands today" statuses must match the table in the root `AGENTS.md`. The contact-gate
  panel uses made-up people and says so.
- **"How it works" and the ecosystem strip** share one content file, `pages/howItWorksContent.ts`: the funnel
  NpiData -> Recruiter CRM -> HireHub; NpiData and HireHub are "Built, not yet run live"; job boards and resume
  parsers are "Planned, optional". Change status there only when the repo docs change. The docs agent mirrors this in
  `documentation/`.

## Tests

Vitest 5 + jsdom + React Testing Library + user-event: 29 files, 206+ tests. Libraries covered: merge-field preview,
quiet-hours display, permission gating, status badge mapping, the query key factory, formatting, sequence-step and
sourcing rules, outbox classification, the API client. Components and pages covered: StatusBadge, ConfirmDialog,
Guard, Shell, How it works, Today, Prospects, Prospect profile and HandoffPanel, Sourcing, Sequences, Templates,
Outbox, Admin. Pages mock `lib/api` with `vi.mock`; the `typeof import(...)` annotation that needs is allowed in test
files only (lint override, deliberate).

Playwright (`e2e/`) runs against the **live API**, no mocks. Run book: seed the database (MockData TestHarness), start the
API, `npx playwright install chromium` once, then `npm run test:e2e` (it starts `npm run dev` itself). The `setup` project
(`auth.setup.ts`) signs in once per demo role and saves the state to `e2e/.auth/` (gitignored); the other specs reuse it.

**E2E needs the rate limiter relaxed.** Start the API with `RateLimiting__LoginPermitLimit=100000` and `RateLimiting__PermitLimit=1000000`
(login is 10/min/IP and global 300/min by default; the suite exceeds both and fails with 429s). Run with `workers: 1`. If the API is down the Vite proxy
answers 500 on `/api`, which the `watch` fixture reports as an API 5xx.

| Spec | What it covers |
|---|---|
| `smoke.spec.ts` | Every screen as every role: loads, heading, no error state, no 4xx/5xx from the API; nav per role; typed-in URLs refused |
| `auth.spec.ts` | Login validation, wrong/unknown credentials, redirect-back, sign out, corrupt/expired session, theme toggle |
| `general.spec.ts` | One h1 per page, 404, skip link, fixed-size text boxes, no sideways scroll at 375px |
| `today`, `prospects`, `prospect-detail`, `outbox`, `templates`, `sequences`, `sourcing`, `admin` `.spec.ts` | Each screen's filters, paging, forms, dialogs, role limits, and cross-checks (tile counts vs lists, banner vs Admin) |
| `public`, `roles`, `workflow` `.spec.ts` | Public pages, nav by role, source -> enrol -> outbox -> hand off |

Every test also fails on an uncaught page error, a console error or an API 5xx (`watch` fixture in `fixtures.ts`).
Specs that create data use `stamp()` names (`e2e ...`) and undo it where the UI allows (templates are set inactive,
sequences switched off, follow-ups completed, suppressions removed). Sourcing needs NpiData; without it those tests skip.
The suite mutates the database; reseed afterwards.

## Known gaps / verification status

- **Verified (in a scratch copy under /tmp, because the repo drive was full):** `generate:check`, `tsc`, `eslint`,
  `vitest` (29 files, 206+ tests passing, including the new `auth.test.tsx`) and `vite build`, all green in one `npm run verify` run on 2026-10-24.
- **Playwright has now been run against the live API** (2026-10-25, fresh seeded DB): 149 passed, 9 skipped, 1 skipped-by-dependency; the last
  failure (workflow Outbox step used the Recruiter, who lacks `ViewOutbox`) was fixed. Skips are data-dependent: NpiData not configured (Sourcing,
  workflow search), too little data for paging, Viewer has no rows. Real bugs the run found and fixed: search ignored (see `WhereSearchCi` in
  Services.Core), `BrandResolver` stack overflow, 404 page without an h1, mobile overflow on Sequences/Templates (`.master-detail`), page past the
  end of a list (Prospects now offers 'Back to the first page'; other list pages may share the gap), no cross-tab sign-out (`storage` listener in
  `auth.tsx`), enrolment results vanishing when the selection cleared (`EnrollmentResults` now lives in `ProspectsPage`).
- **Open product question:** the Viewer role holds `ViewOwnProspects` only and cannot own prospects, so it always sees empty Prospects and Outbox.
- No visual review in a real browser happened: layout, dark theme and responsive behaviour are unchecked beyond code.
- `openapi.json` was generated by the user's run of the API; `api-schema.d.ts` was generated from it with
  `openapi-typescript`. Regenerate both when the API changes (`npm run generate`).
- `package-lock.json` came from an install in a scratch copy; `npm ci` has not been tried on a clean checkout.
- A stray, partial, gitignored `node_modules` may sit in this folder from a failed install on a full disk. Delete it
  and run `npm install` again.
- Admin "Roles and people" is read-only apart from what the API offers (user and team management endpoints do not
  exist yet). Messaging kill switches are shown, not toggled: they are configuration, not UI.
- The job-board and resume-parser entries on How it works use generic wording; the brand names are unconfirmed.
