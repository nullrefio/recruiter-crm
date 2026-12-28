# AGENTS.md

## What this is

The EF Core data layer: entities, their mappings and `DataContext`. No business logic, no services and no
validation beyond what the schema enforces. Single-tenant: `DataContext` derives straight from `ContextBase`,
with no tenant id or tenant query filter (standards §7 does not apply). Do not add one.

## Layout

```
DataContext.cs            The context. 16 DbSets, snake_case naming, lazy loading off, case-insensitive ICU
                          collation, and the Debug-only save validation. Copied from the reference app (minus the
                          calc_distance DbFunction, which this repo has no use for).
DataContextExtensions.cs  UseRecruiterCrmNpgsql(connectionString) and the SlowQueryInterceptor.
Entity/                   One file per entity (16). No enums: they live in Domain.Types.
Configuration/            One IEntityTypeConfiguration per entity that has a relationship or a fluent index.
SCHEMA.md                 Tables, columns, indexes, delete behaviour.
GlobalUsings.cs
```

## The schema

See `SCHEMA.md` for columns and indexes. In brief:

- **Team / AppUser**: `team`, `app_user`: seats, roles and teams. `app_user.role` is a `UserRoleConstants`; the team lead is `team.lead_user_id`, a bare id with no foreign key.
- **Lookup**: `brand`: the brand a prospect belongs to; carries the postal address printed in every marketing email (decision D5).
- **Prospect**: `prospect`: the clinician, stage (`ProspectStageConstants`), owner (`app_user`), optional brand, optional unique NPI, and the prospect's own `time_zone_id` (quiet hours use the recipient's zone, D4).
- **Contact and permission**: `contact_point` (email or phone, personal or practice, stored normalised in `value`), `consent_record` (per contact point and channel: status, method, wording shown, timestamp, withdrawn at), `suppression` (global, keyed by normalised value + type).
- **Contact log**: `activity` (every call, email, text, note, meeting, with the user who logged it), `follow_up_task`.
- **Messaging**: `message_template`, `sequence`, `sequence_step`, `enrollment` (current step, next send at, status), `message` (provider name + id, status, error, direction).
- **Sourcing and hand-off**: `saved_search` (NpiData criteria as text), `handoff` (HireHub candidate id, sync status, attempts, last error).

Decisions worth knowing before you change anything:

- **Contact details never sit on `prospect`.** A phone or email is a `contact_point` with a normalised `value`;
  consent is per contact point **and** channel; a suppression is keyed by the normalised value, not by prospect, so
  it survives a re-sourced duplicate. The `CanContact(prospect, channel)` gate reads all of these.
- **A practice line is a `contact_point` with `Kind = Practice`**, never texted (decision D6).
- **Consent is never deleted.** Withdrawal stamps `withdrawn_timestamp`; the row and the wording shown stay.
- **`activity` and `message` are historical facts.** Every relationship to them is `Restrict`, and the
  context base forces `Restrict` everywhere anyway, so a service must delete dependants explicitly (and for
  these tables should not delete at all).
- **Ownership and assignment columns carry real foreign keys** (`prospect.owner_user_id`, `sequence.owner_user_id`,
  `follow_up_task.assigned_user_id`, `saved_search.owner_user_id`) because visibility is decided by joining through
  the owner's team. **Actor and audit columns are bare Guids with no constraint** (standards §3):
  `team.lead_user_id`, `consent_record.captured_by_user_id`, `activity.logged_by_user_id`,
  `enrollment.enrolled_by_user_id`, `follow_up_task.completed_by_user_id`, `handoff.handed_off_by_user_id`,
  `suppression.prospect_id` and `suppression.added_by_user_id`.
- **`enrollment` has a partial unique index** (`prospect_id, sequence_id` where `status = 1`): at most one *Active*
  enrolment per prospect per sequence. `1` is `EnrollmentStatusConstants.Active`; never renumber it.
- **`message (provider_name, provider_message_id)` is unique** so a replayed webhook cannot create a second row.
  PostgreSQL treats nulls as distinct, so rows without a provider id are unaffected.
- **Dates are UTC `DateTime`.** Quiet hours and send windows are evaluated in `prospect.time_zone_id` by the
  service. What to do when that is null is the contact gate's decision and is **not** defined here.
- `saved_search.criteria_json` is plain text, not jsonb: nothing queries inside it.
- There are no jsonb columns, so `PropertyJson` is not used yet.

## Conventions

- **Physical names are snake_case** via `UseSnakeCaseNamingConvention()`; keys and indexes are `pk_<table>` /
  `fk_<table>_<principal>_<column>` / `ix_<table>_<columns>`. CLR names stay PascalCase.
- **Lazy loading and proxies are both disabled.** Every navigation a mapper touches needs an explicit `Include`.
- Ids are `Guid` with `internal set`, assigned at construction.
- DbSets are `public virtual DbSet<X> X { get; protected set; } = null!;`, named after the entity.
- `[PrimaryKeyExtended(clustered: false)]` on the id, `[Indexed]` on anything a query filters or sorts by,
  `[MaxLengthUnbounded]` on prose columns, nested `MaxLengthValues` on every entity.
- **All `[Indexed]` on one property are either a single bare one or all named.** The package honours only the
  bare attribute when a property carries both, so a column with its own index *and* a composite writes both named
  (`[Indexed(name: "ProspectOwnerUserId", columnIndex: 0)]`). Do not tidy that back to a bare `[Indexed]`.
- **Unique composites stay fluent**, with a comment, in `Configuration/` (see "Deviations" in `src/AGENTS.md`).
  `Nullref.EFCore.Extensions` 2026.922.700's named `IndexedAttribute(name, columnIndex, isUnique)` drops
  `isUnique`, so the attribute form would build a non-unique index without complaint.
- Every enum property carries `[EnumConstraint(typeof(XConstants))]`. In this package version it is a validation
  attribute only: the migration has no CHECK constraint.
- Auditable entities derive from `AuditableEntityBase`; `CreatedBy`/`CreatedTimestamp`/`ModifiedBy`/
  `ModifiedTimestamp` are stamped by `ContextBase`. Do not set them by hand.
- **`[Nullref.Common.EFFunctional.Attributes.IncludeFullTextSearch]` (fully qualified, on purpose) marks the columns
  `ApplySearch()` may search** (note: `ApplySearch()` did nothing in the pinned packages; the services use `WhereSearchCi` instead, see Services.Core): `prospect.first_name`, `prospect.last_name`, `suppression.normalized_value`. Another
  attribute of the same name exists in `Nullref.EFCore.Extensions.Attributes`; that is not the one `ApplySearch` reads.
  Unverified whether it changes the schema; no migration was added for it (see Known gaps).
- A raw `Contains`/`LIKE` on a string column throws `0A000` on PostgreSQL because of the nondeterministic
  collation: use `ApplySearch()` or `WhereContainsCi` (service layer), and never lower-case a column.
- `UseRecruiterCrmNpgsql` is the only place Npgsql is wired (migrations assembly + slow-query interceptor).

## Migrations

They live in `Nullref.RecruiterCrm.DataStorage.Migrations`. **The one existing migration was written by hand**
(see that project's `AGENTS.md` for the verification command). Any change to an entity or configuration here needs
a scaffolded migration there.

## Tests

Nothing tests this project directly yet. `WebsiteApi.ValidatorTests` will check the entity conventions by
reflection.

## Known gaps / verification status

- **Nothing here has been compiled, restored or run** (no .NET SDK was available). The entities, configurations, `DataContext`, `SCHEMA.md`, the migration and the snapshot were all generated
  from one scratch model description. Names were checked against the reference app by eye; nothing was built.
- Step 6 put `IncludeFullTextSearch` on three columns without scaffolding a migration. If the package makes it a schema
  object, the first real `dotnet ef migrations add` will produce one; check the diff before applying.
- Never applied to PostgreSQL. In particular the partial unique index filter (`status = 1`) and the ICU collation
  have only been written, not run.
- `Nullref.EFCore.Extensions` behaviours (that `[Indexed(isUnique: true)]` bare works; that `ContextBase` accepts
  every entity here) are assumed from the reference app, which uses the same attributes.
- `__DataMigration` / a `DataMigration` entity (standards §5) is **not** present. See `src/AGENTS.md`.
- Several design points are decisions for later steps and are *not* settled by the schema: what `CanContact` does when
  `prospect.time_zone_id` is null, how Practice-kind phones are handled for calls (only texting is barred), and which
  fields HireHub needs (a prospect without a personal email cannot be handed off).
