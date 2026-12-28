# SCHEMA.md

Living reference for the `crm` database (PostgreSQL), written from the entities and configurations in this project.
**Hand-derived, not scaffolded**: no .NET SDK was available, so this file, the entities and the migration were all produced
from one model description and have never been compared against a real `dotnet ef` run or a live database. Treat the entities
and `Configuration/` as the source of truth and regenerate the migration (see the Migrations project's `AGENTS.md`).

Conventions: snake_case physical names (`UseSnakeCaseNamingConvention`), `Guid` primary keys (`pk_<table>`, non-clustered, plus an `IX_<Entity>_Id` index),
case-insensitive ICU collation `ci_collation` on every string column, UTC `timestamp with time zone`, enums stored as `integer` (Constants enums in
Domain.Types), every foreign key `Restrict` (the context base forces it). Every table also has the audit columns `created_by`, `created_timestamp`,
`modified_by`, `modified_timestamp`, stamped by the context. Strings are `character varying(n)` unless shown as `text`.

## `team`  (Team)

A group of recruiters led by a team lead. A team lead sees the prospects of every recruiter on the team (decision D2).

| Column | Type | Null | Notes |
|---|---|---|---|
| `id` | uuid | no | primary key |
| `name` | character varying(100) | no |  |
| `lead_user_id` | uuid | yes |  |
| `is_active` | boolean | no | default true |

**Indexes**

- `ix_team_lead_user_id` on (`lead_user_id`)
- `ix_team_name` on (`name`) unique

## `app_user`  (AppUser)

A recruiter seat: someone who logs in. Roles and permissions are read from this row, not from the token (standards section 21). Deactivated (`IsActive`) rather than deleted, so prospects, activities and messages stay attributed.

| Column | Type | Null | Notes |
|---|---|---|---|
| `id` | uuid | no | primary key |
| `first_name` | character varying(100) | no |  |
| `last_name` | character varying(100) | no |  |
| `email` | character varying(254) | no |  |
| `password_hash` | character varying(500) | no |  |
| `role` | integer | no | UserRoleConstants |
| `team_id` | uuid | yes | FK to `team` (Restrict) |
| `is_active` | boolean | no | default true |
| `time_zone_id` | character varying(60) | no | default "America/New_York" |
| `last_login_timestamp` | timestamp with time zone | yes |  |

**Indexes**

- `ix_app_user_email` on (`email`) unique
- `ix_app_user_role` on (`role`)
- `ix_app_user_team_id` on (`team_id`)

## `brand`  (Brand)

Lookup of the brand a prospect belongs to (decision D1: single-tenant, brand is data, not a tenant). Also carries the postal address every marketing email must show (D5).

| Column | Type | Null | Notes |
|---|---|---|---|
| `id` | uuid | no | primary key |
| `code` | character varying(20) | no |  |
| `name` | character varying(100) | no |  |
| `website_url` | character varying(300) | yes |  |
| `postal_address` | character varying(500) | yes |  |
| `sort_order` | integer | no |  |
| `is_active` | boolean | no | default true |

**Indexes**

- `ix_brand_code` on (`code`) unique

## `prospect`  (Prospect)

A clinician being recruited, before they apply. Contact details live in `ContactPoint` and consent in `ConsentRecord`, never on this row.

| Column | Type | Null | Notes |
|---|---|---|---|
| `id` | uuid | no | primary key |
| `first_name` | character varying(100) | no |  |
| `last_name` | character varying(100) | no |  |
| `npi` | character varying(10) | yes |  |
| `taxonomy_code` | character varying(20) | yes |  |
| `profession` | character varying(150) | yes |  |
| `specialty` | character varying(150) | yes |  |
| `city` | character varying(100) | yes |  |
| `state_code` | character varying(2) | yes |  |
| `postal_code` | character varying(20) | yes |  |
| `time_zone_id` | character varying(60) | yes |  |
| `brand_id` | uuid | yes | FK to `brand` (Restrict) |
| `owner_user_id` | uuid | no | FK to `app_user` (Restrict) |
| `stage` | integer | no | ProspectStageConstants |
| `stage_changed_timestamp` | timestamp with time zone | yes |  |
| `notes` | text | yes |  |

**Indexes**

- `ix_prospect_brand_id` on (`brand_id`)
- `ix_prospect_npi` on (`npi`) unique
- `ix_prospect_owner_user_id` on (`owner_user_id`)
- `ix_prospect_last_name_first_name` on (`last_name`, `first_name`)
- `ix_prospect_owner_user_id_stage` on (`owner_user_id`, `stage`)

## `contact_point`  (ContactPoint)

An email address or phone number of a prospect. `Value` is stored normalised (lower-case trimmed email, E.164 phone) so it can be matched against a suppression or an inbound message exactly.

| Column | Type | Null | Notes |
|---|---|---|---|
| `id` | uuid | no | primary key |
| `prospect_id` | uuid | no | FK to `prospect` (Restrict) |
| `type` | integer | no | ContactPointTypeConstants |
| `kind` | integer | no | ContactPointKindConstants |
| `value` | character varying(254) | no |  |
| `entered_value` | character varying(254) | yes |  |
| `source` | integer | no | ContactPointSourceConstants |
| `is_verified` | boolean | no |  |
| `verified_timestamp` | timestamp with time zone | yes |  |
| `is_primary` | boolean | no |  |
| `is_active` | boolean | no | default true |

**Indexes**

- `ix_contact_point_prospect_id` on (`prospect_id`)
- `ix_contact_point_prospect_id_type_value` on (`prospect_id`, `type`, `value`) unique
- `ix_contact_point_type_value` on (`type`, `value`)

## `consent_record`  (ConsentRecord)

Permission to contact one `ContactPoint` on one `ChannelConstants` (decision D4). A grant and its later withdrawal are the same row: `WithdrawnTimestamp` is stamped, nothing is deleted, so "who agreed to what wording, and when" survives. No SMS is sent without a Granted, un-withdrawn row.

| Column | Type | Null | Notes |
|---|---|---|---|
| `id` | uuid | no | primary key |
| `prospect_id` | uuid | no | FK to `prospect` (Restrict) |
| `contact_point_id` | uuid | no | FK to `contact_point` (Restrict) |
| `channel` | integer | no | ChannelConstants |
| `status` | integer | no | ConsentStatusConstants |
| `method` | integer | no | ConsentMethodConstants |
| `wording_shown` | text | no |  |
| `evidence_reference` | character varying(500) | yes |  |
| `consent_timestamp` | timestamp with time zone | no |  |
| `withdrawn_timestamp` | timestamp with time zone | yes |  |
| `withdrawn_reason` | character varying(200) | yes |  |
| `captured_by_user_id` | uuid | yes |  |

**Indexes**

- `ix_consent_record_contact_point_id` on (`contact_point_id`)
- `ix_consent_record_prospect_id` on (`prospect_id`)
- `ix_consent_record_contact_point_id_channel` on (`contact_point_id`, `channel`)

## `suppression`  (Suppression)

The global do-not-contact list, checked before every send (decisions D4, D5). Keyed by the normalised value and its `ContactPointTypeConstants`, not by prospect, so it holds even when the same person is re-sourced under a new prospect row. A suppressed phone blocks every phone-based channel (SMS and calls); a suppressed email blocks email.

| Column | Type | Null | Notes |
|---|---|---|---|
| `id` | uuid | no | primary key |
| `type` | integer | no | ContactPointTypeConstants |
| `normalized_value` | character varying(254) | no |  |
| `reason` | integer | no | SuppressionReasonConstants |
| `detail` | character varying(500) | yes |  |
| `prospect_id` | uuid | yes |  |
| `added_by_user_id` | uuid | yes |  |

**Indexes**

- `ix_suppression_prospect_id` on (`prospect_id`)
- `ix_suppression_type_normalized_value` on (`type`, `normalized_value`) unique

## `message_template`  (MessageTemplate)

Subject and body with merge fields for one channel. Unknown merge fields are rejected when saved, so a stored template always renders.

| Column | Type | Null | Notes |
|---|---|---|---|
| `id` | uuid | no | primary key |
| `name` | character varying(150) | no |  |
| `channel` | integer | no | ChannelConstants |
| `subject` | character varying(300) | yes |  |
| `body` | text | no |  |
| `brand_id` | uuid | yes | FK to `brand` (Restrict) |
| `is_active` | boolean | no | default true |

**Indexes**

- `ix_message_template_brand_id` on (`brand_id`)
- `ix_message_template_name` on (`name`)

## `sequence`  (Sequence)

A named series of steps run against enrolled prospects. Owned by a team lead (decision D2).

| Column | Type | Null | Notes |
|---|---|---|---|
| `id` | uuid | no | primary key |
| `name` | character varying(150) | no |  |
| `description` | character varying(1000) | yes |  |
| `owner_user_id` | uuid | no | FK to `app_user` (Restrict) |
| `is_active` | boolean | no | default true |

**Indexes**

- `ix_sequence_name` on (`name`) unique
- `ix_sequence_owner_user_id` on (`owner_user_id`)

## `sequence_step`  (SequenceStep)

One step of a `Sequence`: which channel and template, how long after the previous step (or the enrolment, for step 1), and the local-time window in which it may be sent.

| Column | Type | Null | Notes |
|---|---|---|---|
| `id` | uuid | no | primary key |
| `sequence_id` | uuid | no | FK to `sequence` (Restrict) |
| `step_number` | integer | no |  |
| `channel` | integer | no | ChannelConstants |
| `message_template_id` | uuid | no | FK to `message_template` (Restrict) |
| `delay_hours` | integer | no |  |
| `send_window_start_hour` | integer | no | default 9 |
| `send_window_end_hour` | integer | no | default 17 |

**Indexes**

- `ix_sequence_step_message_template_id` on (`message_template_id`)
- `ix_sequence_step_sequence_id` on (`sequence_id`)
- `ix_sequence_step_sequence_id_step_number` on (`sequence_id`, `step_number`) unique

## `enrollment`  (Enrollment)

A prospect in a `Sequence`. `CurrentStepNumber` is the last step sent (0 before the first); `NextSendTimestamp` is when the dispatcher should next consider it.

| Column | Type | Null | Notes |
|---|---|---|---|
| `id` | uuid | no | primary key |
| `prospect_id` | uuid | no | FK to `prospect` (Restrict) |
| `sequence_id` | uuid | no | FK to `sequence` (Restrict) |
| `status` | integer | no | EnrollmentStatusConstants |
| `current_step_number` | integer | no |  |
| `next_send_timestamp` | timestamp with time zone | yes |  |
| `enrolled_timestamp` | timestamp with time zone | no |  |
| `enrolled_by_user_id` | uuid | yes |  |
| `completed_timestamp` | timestamp with time zone | yes |  |
| `stopped_reason` | character varying(200) | yes |  |

**Indexes**

- `ix_enrollment_prospect_id` on (`prospect_id`)
- `ix_enrollment_sequence_id` on (`sequence_id`)
- `ix_enrollment_prospect_id_sequence_id` on (`prospect_id`, `sequence_id`) unique, filter `status = 1`
- `ix_enrollment_status_next_send_timestamp` on (`status`, `next_send_timestamp`)

## `message`  (Message)

One outbound or inbound message with its provider id, delivery status and error. With the log-only sender the "provider" is the outbox and nothing leaves the system.

| Column | Type | Null | Notes |
|---|---|---|---|
| `id` | uuid | no | primary key |
| `prospect_id` | uuid | no | FK to `prospect` (Restrict) |
| `contact_point_id` | uuid | yes | FK to `contact_point` (Restrict) |
| `enrollment_id` | uuid | yes | FK to `enrollment` (Restrict) |
| `sequence_step_id` | uuid | yes | FK to `sequence_step` (Restrict) |
| `channel` | integer | no | ChannelConstants |
| `direction` | integer | no | DirectionConstants |
| `status` | integer | no | MessageStatusConstants |
| `from_address` | character varying(254) | no |  |
| `to_address` | character varying(254) | no |  |
| `subject` | character varying(300) | yes |  |
| `body` | text | no |  |
| `provider_name` | character varying(50) | yes |  |
| `provider_message_id` | character varying(200) | yes |  |
| `error_code` | character varying(50) | yes |  |
| `error_message` | character varying(1000) | yes |  |
| `sent_timestamp` | timestamp with time zone | yes |  |
| `delivered_timestamp` | timestamp with time zone | yes |  |
| `received_timestamp` | timestamp with time zone | yes |  |

**Indexes**

- `ix_message_contact_point_id` on (`contact_point_id`)
- `ix_message_enrollment_id` on (`enrollment_id`)
- `ix_message_prospect_id` on (`prospect_id`)
- `ix_message_sequence_step_id` on (`sequence_step_id`)
- `ix_message_status` on (`status`)
- `ix_message_provider_name_provider_message_id` on (`provider_name`, `provider_message_id`) unique

## `follow_up_task`  (FollowUpTask)

A recruiter's to-do against a prospect, with a due date.

| Column | Type | Null | Notes |
|---|---|---|---|
| `id` | uuid | no | primary key |
| `prospect_id` | uuid | no | FK to `prospect` (Restrict) |
| `assigned_user_id` | uuid | no | FK to `app_user` (Restrict) |
| `title` | character varying(200) | no |  |
| `notes` | text | yes |  |
| `is_done` | boolean | no |  |
| `due_timestamp` | timestamp with time zone | no |  |
| `completed_timestamp` | timestamp with time zone | yes |  |
| `completed_by_user_id` | uuid | yes |  |

**Indexes**

- `ix_follow_up_task_assigned_user_id` on (`assigned_user_id`)
- `ix_follow_up_task_prospect_id` on (`prospect_id`)
- `ix_follow_up_task_assigned_user_id_is_done_due_timestamp` on (`assigned_user_id`, `is_done`, `due_timestamp`)

## `saved_search`  (SavedSearch)

NpiData search criteria saved for re-running.

| Column | Type | Null | Notes |
|---|---|---|---|
| `id` | uuid | no | primary key |
| `owner_user_id` | uuid | no | FK to `app_user` (Restrict) |
| `name` | character varying(100) | no |  |
| `criteria_json` | text | no |  |
| `last_run_timestamp` | timestamp with time zone | yes |  |
| `last_result_count` | integer | yes |  |

**Indexes**

- `ix_saved_search_owner_user_id` on (`owner_user_id`)

## `handoff`  (Handoff)

A prospect handed to HireHub as a candidate: when, by whom, the HireHub id and the sync status. The row is the hand-off to the background push, like the reference app's HirehubSyncRun.

| Column | Type | Null | Notes |
|---|---|---|---|
| `id` | uuid | no | primary key |
| `prospect_id` | uuid | no | FK to `prospect` (Restrict) |
| `handed_off_by_user_id` | uuid | no |  |
| `handed_off_timestamp` | timestamp with time zone | no |  |
| `hirehub_candidate_id` | character varying(100) | yes |  |
| `sync_status` | integer | no | HandoffSyncStatusConstants |
| `sync_attempt_count` | integer | no |  |
| `last_sync_attempt_timestamp` | timestamp with time zone | yes |  |
| `synced_timestamp` | timestamp with time zone | yes |  |
| `last_error` | character varying(1000) | yes |  |

**Indexes**

- `ix_handoff_prospect_id` on (`prospect_id`)
- `ix_handoff_sync_status` on (`sync_status`)

## `activity`  (Activity)

Every call, email, text, note and meeting against a `Prospect`, inbound or outbound. Append-only fact: never updated after the fact except to correct a note. A message the system sends also writes an activity.

| Column | Type | Null | Notes |
|---|---|---|---|
| `id` | uuid | no | primary key |
| `prospect_id` | uuid | no | FK to `prospect` (Restrict) |
| `type` | integer | no | ActivityTypeConstants |
| `direction` | integer | no | DirectionConstants |
| `subject` | character varying(300) | yes |  |
| `body` | text | yes |  |
| `outcome` | character varying(100) | yes |  |
| `duration_seconds` | integer | yes |  |
| `occurred_timestamp` | timestamp with time zone | no |  |
| `logged_by_user_id` | uuid | yes |  |
| `message_id` | uuid | yes | FK to `message` (Restrict) |

**Indexes**

- `ix_activity_logged_by_user_id` on (`logged_by_user_id`)
- `ix_activity_message_id` on (`message_id`)
- `ix_activity_prospect_id` on (`prospect_id`)
- `ix_activity_prospect_id_occurred_timestamp` on (`prospect_id`, `occurred_timestamp`)

## Not in this schema yet

- `hirehub_connection` / sync-run style tables (still open: whether the hand-off needs a stored token table like the reference app).
- A data-migration history table (`__DataMigration`): standards section 5 shows one, but the reference app has none and no `Migration` entity type exists in the
  reference repos or in `Nullref.EFCore.Extensions`; it was deliberately not invented. See `AGENTS.md`.
