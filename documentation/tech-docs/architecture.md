# Architecture summary

**Status: a summary of `src/AGENTS.md` and each project's `AGENTS.md`, which remain the source of truth. Nothing was run; see "Known gaps" below.**

## Shape

Single-tenant, copied project for project from the reference app's `src` folder with the names changed. 15 .NET projects in `src/RecruiterCrm.slnx` plus the React website as an npm project (not in the solution).

```
Domain.Types  <-  Infrastructure  <-  DataStorage  <-  Integrations.Hirehub  <-  Services.Core  <-  WebsiteApi
                                  <-  Integrations.Messaging  <-----------------/
                  Migrations <- DataStorage + Infrastructure
                  MockData <- DataStorage + Infrastructure;  MockData.TestHarness <- MockData
```

| Layer | What it is |
|---|---|
| `Domain.Types` | Enums (`...Constants`, `Unknown = 0` first), permission names |
| `Infrastructure` | Settings POCOs, merge-field language, normalisers (phone, email), quiet hours, send window, unsubscribe token, password hashing |
| `DataStorage` | EF Core entities and mappings, `DataContext`, `SCHEMA.md` (16 tables), PostgreSQL database `crm` |
| `DataStorage.Migrations` | Migration runner (`Database.Migrate()`); the API never migrates. `InitialCreate` was written by hand |
| `Integrations.Messaging` | `IMessageSender` (log-only default, Twilio, email via SES v2), webhook verifiers and parsers |
| `Integrations.Hirehub` | Hand-off gateway and the queue sync |
| `Services.Core` | Feature slices (`Features/<Feature>/{Models,Services,Utilities}`), `RecurringJobs/`, the CQRS source generator |
| `WebsiteApi` | REST API v1 on port 6270, JWT, MediatR, hosts `RecurringJobWorker` in-process |
| `Website` | React, Vite, TanStack Query on port 5714; the client types are generated from `openapi.json` |

## Rules that shape the design

- **One send gate.** `IContactGateService.CanContact` is the only place contact rules live. `MessageDeliveryService` is the only class that holds a sender, asks the gate, queues the row, asks again and sends. A reflection test (`NoCodePathSendsWithoutTheGateTests`) fails if another class can reach a sender.
- **Integrations never throw into the caller.** Gateways return result objects; each has an off or null implementation and a kill switch.
- **Two separate kill switches** (`Messaging:SmsEnabled`, `Messaging:EmailEnabled`), read at start-up, off by default. When off, the log-only sender records the message as sent with provider `LogOnly` and delivers nothing.
- **Permissions come from the database**, not the token (the token has no role claim). Roles: Admin, TeamLead, Recruiter, Viewer. Row scope (own, team, all) is applied in the services; a row outside the scope is a 404.
- **Everything leaves a record.** Every message, blocked or failed, writes an `activity` row in the same save.
- **One API instance.** Recurring jobs run inside the API process, and the guard against a double send is a ten-minute lease, not a lock.
- **Services are the logic; controllers are one line** (`_mediator.Send`). The deliberate exceptions (login, webhooks, unsubscribe) are listed in `WebsiteApi/AGENTS.md`.

## Background work

`RecurringJobWorker` runs one `PeriodicTimer` loop per job: `SequenceDispatchJob` (every `Messaging:DispatchIntervalMinutes`, default 5) calls `DispatchDueSteps()`; `HandoffSyncJob` (every `Hirehub:SyncIntervalMinutes`, default 5) pushes queued hand-offs. `RecurringJobs:Enabled=false` turns both off.

## Known gaps / verification status

- The owner reports that the solution builds (they committed their own compile fixes in the commit `update`). The authors of these documents had no .NET SDK, so **they did not build or test anything**; no one has reported `dotnet test` results, migrations applied to PostgreSQL, or an end-to-end run.
- The `InitialCreate` migration and its snapshot are hand-written; regenerate or verify with `dotnet ef` (see the Migrations project's `AGENTS.md`).
- Deliberate deviations from `standards.md` are listed in `src/AGENTS.md` with "do not fix this back" notes.
