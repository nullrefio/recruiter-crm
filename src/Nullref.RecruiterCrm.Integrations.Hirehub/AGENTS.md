# AGENTS.md

## What this is

The hand-off of a prospect to HireHub as a candidate, adapted from
The reference app's HireHub integration project (never throws, off by default, `SourceUpdatedAt` makes a repeat push safe,
batch-only writes, external id = the row's own `Id`). The behaviour and the known gap are in `../../documentation/tech-docs/sources.md`.

Dependencies flow **DataStorage <- Integrations.Hirehub <- Services.Core**. This project reads and writes the `handoff` table through
`DataContext` and never references Services.Core, which is why `HirehubHandoffSyncService` takes "now" as an argument and has no `ServiceBase`.

## Layout

```
Models/             HirehubPushResult (+ HirehubPushOutcome), HirehubCandidate (the whole payload), HirehubSyncResult
Services/           IHirehubGateway / HirehubGateway   the only door to HireHub: PushCandidates(batch) -> one result per candidate; never throws; off = Skipped
                    HirehubClientFactory               builds the generated client from the settings
                    IHirehubHandoffSyncService / HirehubHandoffSyncService   SyncQueued(now): reads Queued and due Failed handoff rows, batches, records the outcome on each row
ServiceInstallers/  HirehubInstaller                   binds Hirehub settings, registers the HttpClient, the client factory and the scoped client
Utilities/          ProspectExtensions   HandoffEmail/HandoffPhone (pick), ToHirehubCandidate, SourceUpdated, ToHirehubModel
                    HirehubText (Clip, ToUtc, Latest), HirehubExternalId
GlobalUsings.cs
```

`HirehubSettings` is in `Infrastructure`. The queue is the `handoff` table (`Queued` -> `Synced` or `Failed`); `HandoffService.HandOff` in Services.Core
inserts the Queued row and `HandoffSyncJob` (a `RecurringJobBase` in Services.Core) calls `SyncQueued` every `Hirehub:SyncIntervalMinutes`.

## Rules this project keeps

- **The gateway never throws at its caller.** A HireHub error code (`validation_failed`, `email_belongs_to_another_candidate`, ...) is in `Result.Code`; match on the code,
  never the text. An unreachable host stores the fixed sentence "HireHub could not be reached.", never the exception's text (it can carry a URL).
  `IsFatal` marks what fails every record the same way (401, 429, `integration_client_inactive`, `token_not_bound_to_client`, `too_many_failed_authentications`): the sync stops
  and does not count an attempt, so a bad token cannot exhaust every waiting hand-off.
- **Kill switch.** `HirehubSettings.IsConfigured` = `Enabled` **and** a token **and** a parseable base URL. Until then the gateway returns `Skipped` for every candidate and
  `SyncQueued` reads nothing; rows stay Queued. The installer still registers a client without a token (the package refuses to build one without) using a placeholder that is never sent.
- **Only a name, an email and a phone leave** (`HirehubCandidate` is the whole payload; a test pins its property list). Stage, notes, activity, consent and suppression never do.
  The email is an active **personal** address only; the phone an active **personal** number only (a practice line is never a candidate's phone).
- **A prospect with no personal email cannot be pushed** (HireHub requires `Email`). `HandoffService` refuses up front; if the email disappears after the hand-off, the sync row fails
  with a clear reason without calling HireHub. An address is never invented.
- **External id = the prospect's `Id`** ("D" format). **`SourceUpdatedAt`** = the latest `CreatedTimestamp`/`ModifiedTimestamp` of the prospect and of the email and phone used, so a
  changed email is a newer payload HireHub takes and an unchanged prospect repeats an identical one it ignores (`Unchanged`): pushing twice is safe.
- **Every write is a batch** (`Candidates.UpsertBatchAsync`), at most 250 (`HirehubSettings.MaxBatchSize`); `Hirehub:SyncBatchSize` (default 100) is clamped to that. A push of one is a batch of one.
- **Row states.** Created/Updated/Unchanged -> `Synced` (HireHub's id stored, error cleared). Failed -> `Failed`, attempt +1 (not for a fatal one), retried after
  `Hirehub:RetryDelayMinutes` (15) until `Hirehub:MaxAttempts` (5); `HandoffService.Retry` resets it. Skipped -> row untouched.
- Methods are bare verbs with no `Async` suffix.

## Configuration

`Hirehub` section (`appsettings.json` ships it with `Enabled: false` and an **empty** `ApiToken`):

| Key | Default | |
|---|---|---|
| `Enabled` | `false` | the kill switch |
| `BaseUrl` | `https://integration.hirehub.cc` | host only |
| `ApiToken` | empty | `hh_...`, from HireHub Admin > Integrations; supply as `Hirehub__ApiToken`. Never commit it |
| `SyncBatchSize` | `100` | hand-offs per `:batch` request (1 to 250) |
| `SyncIntervalMinutes` | `5` | how often `HandoffSyncJob` looks (1 to 60) |
| `MaxAttempts` | `5` | a failed hand-off is retried until it has failed this often |
| `RetryDelayMinutes` | `15` | wait between tries |

## Differences from the reference app (deliberate)

- **No encrypted stored token, no admin screen, no `ISecretProtector`.** The token comes from configuration only. If an admin screen is wanted later, copy `HirehubConnectionService` and `SecretProtector`.
- **No sync-run table, no progress, no worker of its own.** The `handoff` table is the queue and `HandoffSyncJob` is the timer (same `RecurringJobBase` as the sequence dispatcher).
- **No 429 wait-and-retry or request pacing**: a 429 is fatal for the run and the next interval tries again. One batch of up to 250 per interval is far below HireHub's 600 requests a minute.
- Only candidates are pushed. No users, jobs, applications, resumes or withdrawals; nothing is read from HireHub.

## Known gaps / verification status

- **Nothing here has been compiled, restored or run** (no .NET SDK was available).
- `Nullref.HireHub.IntegrationApi.ApiClient` 2026.1227.2135 is batch-write only; the type names used by `HirehubGateway` (`BatchUpsertIntegrationCandidatesModel`,
  `BatchIntegrationCandidateItemModel`, `IntegrationCandidateBatchItemResultModel`, `IntegrationBatchItemStatusConstants`, `IntegrationProblem`, `ApiException<T>`) were copied from
  The reference app by eye. **The real `HirehubGateway` has no test**: faking the generated client's interface was not attempted without a compiler. The code above it is tested against `FakeHirehubGateway`.
- Nothing has been run against a real or local HireHub. HireHub's rules for a candidate (e.g. email uniqueness: `email_belongs_to_another_candidate`) are only known from the reference app.
- The sync was written for one API instance; two could push the same row (harmless, HireHub ignores the repeat).
- A hand-off is not withdrawn or unlinked in HireHub if the prospect is later changed or opted out; nothing here calls `Candidates.UnlinkBatchAsync`.
