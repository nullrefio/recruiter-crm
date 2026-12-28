# AGENTS.md

## What this is

The design-time host for EF Core migrations, where the migrations themselves live, and the runner the deploy
pipeline invokes before starting the API (the API never migrates itself, standards §6). Database name: **`crm`**.

`UseRecruiterCrmNpgsql` in `Nullref.RecruiterCrm.DataStorage` sets `MigrationsAssembly` to this project, so
migrations land in `Migrations/` here rather than in the data layer.

## Layout

```
DataMigrationContext.cs        DataContext subclass whose only job is the history table __ef_migration.
DesignTimeDbContextFactory.cs  What dotnet ef builds (always a DataMigrationContext). Env POSTGRES_CONNECTION_STRING,
                               falling back to Host=localhost;Database=crm;Username=postgres (no password committed).
Program.cs                     The runner: Database.Migrate(). Exit code 0 on success, 1 on any failure.
Migrations/                    20261024120000_InitialCreate.cs + DataMigrationContextModelSnapshot.cs  (HAND-WRITTEN)
appsettings.json               Serilog (compact JSON to the console) and an empty ConnectionStrings:Default.
GlobalUsings.cs
```

## HAND-WRITTEN MIGRATION: regenerate it

**`InitialCreate` and the model snapshot were written by hand, not scaffolded**, because no .NET SDK was available.
They were produced from the same model description as the entities and modelled on the reference app's generated
migration and snapshot, so they should be close, but they are unverified and the snapshot is the one thing the
standard says never to hand-edit (§6). Before anything is applied anywhere, with an SDK:

1. Verify. From this folder:

   ```
   dotnet ef migrations add Check -p . -s . --context DataMigrationContext
   ```

   The generated `Check` migration's `Up()` must be **empty**. Anything in it is a difference between the hand-written
   migration/snapshot and the model; fix the hand-written files (or, simpler, do step 2). Then remove it:

   ```
   dotnet ef migrations remove -p . -s . --context DataMigrationContext
   ```

2. Or replace. Nothing is deployed, so it is safe to delete `Migrations/20261024120000_InitialCreate.cs` and
   `Migrations/DataMigrationContextModelSnapshot.cs` and scaffold properly:

   ```
   dotnet ef migrations add InitialCreate -p . -s . --context DataMigrationContext
   ```

   Then finish it the standards §6 way: move the `[DbContext]`/`[Migration]` attributes from the `.Designer.cs`
   onto the migration class, delete the `.Designer.cs`, make the namespace file-scoped, keep `#nullable disable`.
   Read the `Up()` (jsonb vs text, indexes, `Restrict` deletes, the filtered unique index on `enrollment`) before
   committing, and update this section to say it is now scaffolded.

Things to look at in particular: the `enrollment (prospect_id, sequence_id)` index must be `unique: true` with filter
`status = 1`; the other unique composites (`contact_point`, `sequence_step`, `message`, `suppression`) and the unique single
columns (`team.name`, `app_user.email`, `brand.code`, `prospect.npi`, `sequence.name`) must be `unique: true`; and every `[EnumConstraint]` will produce no CHECK constraint in this package version.

## Commands

Run from this project's folder:

```
dotnet ef migrations add <PascalName> -p . -s . --context DataMigrationContext
dotnet ef migrations remove              -p . -s . --context DataMigrationContext
dotnet run                               # the runner: apply migrations
```

**Always `--context DataMigrationContext`.** EF filters a migrations assembly by the exact context type, and
`DataMigrationContext` carries this schema's history table `__ef_migration` (not EF's default
`__EFMigrationsHistory`). A migration generated against plain `DataContext` would be found by nothing.

The runner reads `ConnectionStrings:Default` through `StandardConfig(args)`: `appsettings.json`, then
`appsettings.development.json` (Debug builds only; git-ignored, per developer), then the command line, then
environment variables, so `ConnectionStrings__Default` wins. A local value such as
`Host=localhost;Database=crm;Username=postgres;Password=<yours>` belongs in the git-ignored file, never in
`appsettings.json`.

## Conventions

- **Migrations are append-only once shared.** Editing or removing one applied anywhere but your own machine gives
  two developers different schemas under one history.
- Name them for what they do (`AddProspectTimeZone`, not `Update3`).
- The schema is defined by the entities and `Configuration/` classes in `Nullref.RecruiterCrm.DataStorage`. Change
  those and scaffold; never hand-write a migration to make the database differ from the model.
- **Do not insert seed or permission rows in a migration** (standards §6). Seeding belongs to MockData or a service
  guarded by an "is empty" check.
- **No `calc_distance` step and no `__DataMigration` table.** The reference app has a hand-written SQL function the
  runner ensures; this repo has none. Standards §5/§6 mention a data-migration history entity and
  `Manual/*.cs : IMigration<TDb>` data migrations, but no such type exists in the reference app, npi, HireHub
  or the `Nullref.EFCore.Extensions` package, so none was invented. Add the runner step when a data migration is
  actually needed and the type's shape is known.

## Tests

None. The migration is checked by reading it and by the runner applying it.

## Known gaps / verification status

- **Not compiled, not scaffolded, not applied.** See "HAND-WRITTEN MIGRATION" above. The runner has never been run.
- The history table name (`__ef_migration`) and collation are copied from the reference app and untested here.
- `Program.cs` assumes `Serilog` types arrive transitively from the `Serilog.*` package references, as in the reference app.
