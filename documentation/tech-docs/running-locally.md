# Running it locally

**Status: assembled from the projects' `AGENTS.md` files. The authors had no .NET SDK and ran none of these commands. The owner reports the solution builds; every step below is unverified. If a step fails, the project's own `AGENTS.md` is the better source.**

## Prerequisites

.NET SDK 10.0.100 or newer feature band (`src/global.json` rolls forward to the latest feature), Node.js 22.22.2 or later with npm, a local PostgreSQL server, and access to https://nuget.nullref.io, where the `Nullref.*` packages come from (see `src/nuget.config`).

## 1. Create the database

Create an empty PostgreSQL database named **`crm`** (the application creates the tables; the migration runner does not create the database).

## 2. Local settings (all git-ignored)

No connection string or key is committed. The pattern `appsettings.[Dd]evelopment.json` is git-ignored; create the files below by hand, or use environment variables instead.

`src/Nullref.RecruiterCrm.WebsiteApi/appsettings.Development.json`:

```json
{
  "ConnectionStrings": { "Default": "Host=localhost;Port=5432;Database=crm;Username=<user>;Password=<password>" },
  "Jwt": { "SigningKey": "<at least 32 characters>" },
  "Messaging": {
    "PublicBaseUrl": "http://localhost:6270",
    "UnsubscribeSigningKey": "demo-unsubscribe-signing-key-0123456789abcdef"
  }
}
```

Each of the API and migrations folders has a committed `appsettings.development.example.json`. Copy it to `appsettings.development.json` (gitignored) and set your local postgres password; the `MockData.TestHarness` needs the same `ConnectionStrings` block in its own file.

Also create `appsettings.development.json` with the same `ConnectionStrings` block in `Nullref.RecruiterCrm.DataStorage.Migrations` and `Nullref.RecruiterCrm.MockData.TestHarness` (these are console apps; in a Debug build they read it, in any build environment variables win). The unsubscribe key above is the harness's demo value, so the unsubscribe links it prints work against this API. Leave `Messaging:SmsEnabled` and `EmailEnabled` at their default, false.

Without a connection string, the API in Development boots on an empty in-memory database so Swagger can be browsed. Any other environment refuses to start.

## 3. Apply the migrations

```
cd src
dotnet run --project Nullref.RecruiterCrm.DataStorage.Migrations
```

`InitialCreate` was written by hand, so the first run is the first test of it. If it fails, see the Migrations project's `AGENTS.md` for regenerating it with `dotnet ef` (always `--context DataMigrationContext`).

## 4. Put data in

Pick one:

**Demo data (destructive).** Deletes every row, then seeds two teams, 12 users, 1,000 prospects, three sequences and 90 days of history:

```
dotnet run --project Nullref.RecruiterCrm.MockData.TestHarness
```

It asks you to type the database name to confirm (`--MockData:Confirm=true` skips that when input is redirected), refuses a non-local host unless `MockData:AllowRemote=true`, and prints the demo logins and how to try STOP and unsubscribe. Never run it against a database you care about.

**A real first administrator.** On an empty database, with the details in environment variables (the password is never taken from the command line):

```
set SeedAdmin__Email=you@example.com
set SeedAdmin__Password=<policy-compliant password>
set SeedAdmin__FirstName=First
set SeedAdmin__LastName=Last
dotnet run --project Nullref.RecruiterCrm.WebsiteApi -- seed-first-admin
```

Exit codes: 0 created, 2 users already exist, 3 details refused, 1 other.

## 5. Start the API and the website

```
dotnet run --project Nullref.RecruiterCrm.WebsiteApi        # http://localhost:6270, Swagger at /api/swagger
cd Nullref.RecruiterCrm.Website
npm install
npm run dev                                                  # http://localhost:5714, /api proxied to 6270
```

`VITE_API_TARGET` points the dev proxy somewhere else. Run **one** API instance.

## Demo logins (after the demo seed)

Shared password `Demo-password-1`.

| Email | Role |
|---|---|
| morgan.hale@example.com | Admin |
| dana.whitfield@example.com | TeamLead (Physician Search Team) |
| marcus.bell@example.com | TeamLead (Nursing and Allied Team) |
| priya.raman@example.com | Recruiter |
| riley.chen@example.com | Viewer |

(Seven more recruiters are listed in `src/Nullref.RecruiterCrm.MockData/AGENTS.md`.) The product UI never mentions the demo data.

## Checks

```
dotnet build RecruiterCrm.slnx
dotnet test RecruiterCrm.slnx
cd Nullref.RecruiterCrm.Website && npm run verify
```

`npm run test:e2e` (Playwright) needs the seeded database, the running API, `npx playwright install chromium` once, and NpiData configured for the sourcing flow. The suite is described in the Website `AGENTS.md`; it has never been run.

## What will not work without more setup

Sourcing needs `NpiData__BaseUrl`. Hand-off needs `Hirehub__Enabled=true` and a token. Real texts and emails need provider accounts, the switches and, for US texting, A2P 10DLC registration. With none of them, the app runs fully on the log-only outbox.
