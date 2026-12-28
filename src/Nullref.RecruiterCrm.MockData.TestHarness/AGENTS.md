# AGENTS.md

## What this is

The console app that runs `MockDataSeeder.Seed` against a real PostgreSQL database. **Destructive**: with
`MockData:PurgeData=true` (default) it deletes all application data first. Never run it from API startup, never point it at a
database you care about. The tables must already exist (apply the migrations first; a missing table prints a hint).

## Layout

```
Program.cs        config, safeguards, seed, report
appsettings.json  Serilog, ConnectionStrings:Default (empty), MockData:* keys
GlobalUsings.cs
```

## Configuration (`MockData:*`, overridable by environment `MockData__X`)

`PurgeData`, `SmallTest`, `ProspectCount` (985 + 15 showcases = 1,000), `Confirm` (type the database name; otherwise the app asks
interactively), `AllowRemote` (default false: non-local hosts are refused), `PublicBaseUrl` (default `http://localhost:6270`),
`UnsubscribeSigningKey` (default the demo key; use the API's own `Messaging:UnsubscribeSigningKey` if it differs).

Exit codes: 0 ok, 1 failure, 2 not confirmed.

## Output

Counts, the demo logins (shared password `Demo-password-1`; see `Nullref.RecruiterCrm.MockData/AGENTS.md`), the showcase descriptions,
how to exercise STOP (S1 phone) and unsubscribe (S2 URL), and how to make tokens:
`UnsubscribeToken.Create(Messaging:UnsubscribeSigningKey, contactPointId)`. Run the API with the same `Messaging__PublicBaseUrl` and
`Messaging__UnsubscribeSigningKey` the report prints.

## Known gaps / verification status

- **Not compiled, restored or run** (no .NET SDK was available). Never run against PostgreSQL.
