# AGENTS.md

## What this is

The feature-sliced service layer: `Features/<Feature>/{Models,Services,Utilities}`, `ServiceBase`, the
sequence engine and `RecurringJobs/`. The CQRS source generator (`Nullref.Analyzers.CommandQueryGenerator`) runs
here. No `HttpContext`, controllers or filters (standards §1). Written from step 4 onward.

## Layout

```
ServiceBase.cs             ServiceBase : DatabaseService : LoggerContainer. protected _context, _logger, _userContextService,
                           _serviceConfiguration, _localCache, _dateService
IServiceConfiguration.cs   Context, LoggerFactory, UserContextService, LocalCache, DateService, BrandResolver
ServiceConfiguration.cs    [ScopedLifetime] implementation of it
UserContextModel.cs        BaseUserContextService with HasUserValue; NOT [ScopedLifetime] (the host registers it once, see below)
DbExtensions.cs            GetQueryCountCache, WhereContainsCi (copied from the reference app)
Resolvers/                 ResolverBase<TKey,TResult>, BrandResolver (per-request cache of the brand lookup)
Features/
  Auth/                    Login (local JWT), GetProfile, ChangePassword; TokenService
  Authorization/           AccessService: the caller's seat, permission checks, the row scope for prospects; RolePermissions table
  Setup/                   SetupService.SeedFirstAdmin (is-empty guard)
  Sourcing/                NpiData search, add results as prospects (SourcingService), saved searches (SavedSearchService);
                           Gateway/ holds INpiDataGateway, NpiDataGateway, NullNpiDataGateway and our own search shapes
  Prospect/                list (paged, scoped), find, create, update, change stage, reassign, contactability
  ContactPoint/            a prospect's emails and phones (normalised; never deleted)
  Consent/                 record and withdraw consent per contact point and channel
  Suppression/             the global do-not-contact list (Admin only)
  ContactGate/             IContactGateService.CanContact: the single send gate (caller-free)
  Activity/                the contact log: a prospect's timeline, log a call/note/meeting, correct a note; ToActivity(message) for the pipeline
  MessageTemplate/         templates: list/find, merge-field catalogue, preview, create, update (merge fields validated at save); MergeValueBuilder fills the fields for a prospect
  Sequence/                sequences and numbered steps: list/find, create, update, replace steps (only while unused)
  Enrollment/              enrol prospects in a sequence (bulk, per-prospect results), pause, resume, remove, list
  FollowUpTask/            to-dos against prospects: list by view (open, due today, overdue, done), summary counts, create, update, complete, reopen
  Inbound/                 webhook intake (step 10): OptOutService, InboundMessageService, DeliveryStatusService, InboundWebhookService, DeliveryStatusRules
  Unsubscribe/             UnsubscribeService (token link, GET info / one-click POST)
  User/                    IUserService.Get: a read-only, scoped, paged list of users for pickers and names (step 13a)
  Team/                    ITeamService.Get: a read-only list of the teams the caller may see (step 13a)
  Handoff/                 HandoffService (hand a prospect to HireHub: stage, end sequences, queue the push, Retry); HandoffExtensions
  Message/                 the outbox (list/find), the kill-switch status, MessageDeliveryService (the only holder of a sender: gate -> compose -> send), MessageComposer
  SequenceDispatch/        ISequenceDispatchService.DispatchDueSteps: sends due steps, advances enrolments
RecurringJobs/             IRecurringJob, RecurringJobBase, SequenceDispatchJob (timer lives in WebsiteApi/HostedServices)
GlobalUsings.cs
```

## Constructor arguments

`TestBase.GetService<T>(extraCtorArgs)` builds a service by reflection with `IServiceConfiguration` first. Every
other dependency is listed here; when you add one, update this table and the test project's `AGENTS.md`.

| Service | Constructor arguments after `IServiceConfiguration` |
|---|---|
| `AccessService` | none |
| `AuthService` | `ITokenService` |
| `SetupService` | none |
| `SourcingService` | `IAccessService`, `INpiDataGateway` |
| `SavedSearchService` | `IAccessService`, `ISourcingService` |
| `ProspectService` | `IAccessService`, `IContactGateService`, `IContactPointService` |
| `ContactPointService` | `IAccessService` |
| `ConsentService` | `IAccessService` |
| `SuppressionService` | `IAccessService` |
| `ContactGateService` | none (it takes no caller) |
| `ActivityService` | `IAccessService` |
| `FollowUpTaskService` | `IAccessService` |
| `MessageTemplateService` | `IAccessService` |
| `SequenceService` | `IAccessService` |
| `EnrollmentService` | `IAccessService` |
| `MessageService` | `IAccessService` |
| `MessagingStatusService` | `IAccessService`, `MessagingSettings` |
| `MessageDeliveryService` | `IContactGateService`, `IMessageSenderSelector`, `MessagingSettings` |
| `SequenceDispatchService` | `IMessageDeliveryService`, `MessagingSettings` |
| `OptOutService` | none |
| `InboundMessageService` | `IOptOutService` |
| `DeliveryStatusService` | `IOptOutService` |
| `InboundWebhookService` | `IInboundMessageService`, `IDeliveryStatusService`, `ISnsMessageVerifier`, `ISnsSubscriptionConfirmer`, `MessagingSettings` |
| `UnsubscribeService` | `IOptOutService`, `MessagingSettings` |
| `HandoffService` | `IAccessService` |
| `UserService` | `IAccessService` |
| `TeamService` | `IAccessService` |
| `SequenceDispatchJob` (not a `ServiceBase`; singleton) | `ILoggerFactory`, `IServiceScopeFactory`, `MessagingSettings` |
| `NpiDataGateway` (not a `ServiceBase`; `LoggerContainer`) | `ILoggerFactory`, `NpiDataClient?` (optional, defaults to null) |
| `TokenService` (not a `ServiceBase`) | `JwtSettings`, `IDateService` |

## Auth and authorization

- **Login is a local JWT** (standards §21). `JwtSettings` (`Issuer`, `Audience`, `SigningKey`, `ExpirationDays`) is
  bound from the `Jwt` section by the host (`WebsiteApi/Startup`, step 12) and registered as a singleton; the same instance signs and verifies.
  The token carries `NameIdentifier` (user id), `Email` and a `jti`. **It carries no role and no permissions**: both are
  read from the `app_user` row on every request, so deactivating a seat or changing a role takes effect immediately.
  (the reference app puts a role claim in the token; this repo does not, per the standard. Do not add one.)
- `UserContextMiddleware` (WebsiteApi) copies the `NameIdentifier` claim into `UserContextModel.UserId`; services read
  `_userContextService.UserId` and **never take a caller id as a parameter**. Anonymous is `Guid.Empty`.
- **`IAccessService` is the one place a caller is resolved.** `GetCaller()` returns a `CallerSeat` (id, role, team id,
  time zone) for an *active* seat, else `UnauthorizedException` (anonymous) or `ForbiddenException` (unknown or
  deactivated seat). `Require(permission)` adds the permission check. Nothing is cached between calls, on purpose.
- **Roles map to permissions in one table, `Features/Authorization/Utilities/RolePermissions.cs`.** The decisions:
  - **Admin** holds every defined permission.
  - **TeamLead** = the Recruiter set plus `ViewTeamProspects`, `ManageTemplates`, `ManageSequences`, `ViewOutbox`
    (view/edit the team's prospects, own sequences and templates, manage follow-ups, view outbox, hand off).
  - **Recruiter**: `ViewOwnProspects`, `EditProspects`, `SourceProspects`, `HandOffProspects`, `ManageConsent`,
    `LogActivity`, `ManageFollowUps`, `ViewTemplates`, `ViewSequences`, `EnrollProspects`.
  - **Viewer**: `ViewOwnProspects`, `ViewTemplates`, `ViewSequences`, `ViewOutbox`; nothing that writes.
  - `Unknown` (and any undefined value) holds nothing.
  - `SendMessages`, `ManageSuppression`, `ManageUsers`, `ManageTeams`, `ManageSettings`, `ViewAllProspects` are Admin only.
  - A change to this table is a change to who can do what: change the tests in `RolePermissionsTests` with it.
- **The row scope comes from which view permission is held**, applied by `IAccessService.VisibleProspects(caller)`:
  `ViewAllProspects` = every prospect; `ViewTeamProspects` = own prospects plus those of owners on the caller's team
  (a team lead with no team sees only own); otherwise only own. A Viewer is scoped like a recruiter (own rows) and cannot
  write. Reads and writes both start from this query, so a client filter can only narrow it. A prospect outside the
  scope is `EntityNotFoundException`, indistinguishable from one that does not exist.
- The controller attribute (`WebsiteApi/Attributes/HasPermissionAttribute`) is only the first gate; it calls
  `IAccessService.GetPermissions()`. The service-level check is the real one.
- **`SetupService.SeedFirstAdmin`** creates the first Admin when, and only when, `app_user` is empty (else
  `EntityExistsException`). It is a service guarded by an "is empty" check, not a migration or `HasData`
  (standards appendix A). It is **not a `[CommandMethod]`**: it is for an operator tool or a test, not the API. The
  check and the insert are not atomic (two simultaneous first-run calls could both pass); acceptable because it is not
  exposed.
- Not built: user and team management (`ManageUsers`/`ManageTeams` exist as permissions but there is no service that
  creates, edits or deactivates a user or a team other than the seed; the MockData harness (step 14) creates the demo users and teams
  directly through `DataContext`; the only user and team services are the read-only lists below), self-registration (none by
  design), emailed password reset (no reset-token table in the schema). `ChangePassword` needs the current password.
- Login does not say which part failed: unknown email, wrong password and deactivated seat are the same
  `UnauthorizedException`, and an unknown email still pays for one password hash.

## Users and teams, read-only

The API had no way to list users or teams (only `GET auth/me`), so the website could not build an owner picker or a follow-up assignee list.
Two small read slices were added after step 13; nothing writes.

- **`IUserService.Get(UserListQueryModel)`** (`[QueryMethod]`, paged; filters `RoleFilter`, `TeamFilter`, `IsActive`; search on first name, last name, email;
  default sort last name). `UserModel`: `UserId`, `FirstName`, `LastName`, `Email`, `Role`, `TeamId`, `TeamName`, `IsActive`. **No password hash, time zone or
  last-login time**; a test serialises the result and checks the stored hash is not in it.
- **Scope (the safest rule that still works): Admin (holds `ManageUsers`) sees every user; everyone else, whatever the role, sees themselves and the members
  of their own team, and nobody else.** A caller with no team sees only themselves: a null team id must never match other users who also have none (the admin
  has none). A filter can only narrow. Deactivated users are listed with `IsActive = false` (a prospect or follow-up they hold can still be shown by name);
  a picker asks for `IsActive = true`. Teammates' email addresses are visible to teammates; that is deliberate (same team) and the only personal field besides the name.
- **`ITeamService.Get()`** (`[QueryMethod]`, not paged; a handful of teams): Admin (holds `ManageTeams`) sees all teams including inactive ones, everyone else only
  their own team (an empty list with no team). `TeamModel`: `TeamId`, `Name`, `LeadUserId`, `LeadName` (one batch lookup; `Team.LeadUserId` has no foreign key),
  `IsActive`, `MemberCount` (active users).
- **No new permission.** Both use `ViewOwnProspects` as the first gate (every role that can sign in holds it, the same "any active seat" meaning the prospect
  reads use; the controllers list all three view permissions like `ProspectController`). The role table is unchanged. The row scope above is the real rule.
  If a role is ever added that must not see colleagues, add a `ViewUsers` permission then (two steps: the enum value, then the `RolePermissions` row and its test).
- Not built: creating, editing, deactivating or role-changing a user, creating or editing a team, moving a user between teams (`ManageUsers` and `ManageTeams` still
  guard nothing but the role list).

## Sourcing

- **`INpiDataGateway` is the only code that touches `Nullref.NpiData.ApiClient`.** It returns our own shapes
  (`NpiSearchCriteria`, `NpiProviderSummary`, `NpiSearchOutcome`), not NpiData's generated types, and **never throws**: a
  failure is `NpiSearchOutcome.Succeeded == false` with a message safe to show. It fixes four things the caller cannot
  change: individuals only, active only, not HHS-OIG excluded (`ExclusionFilterConstants.NotExcluded`), practice-location address.
- **`ProviderGetAsync` is called with named arguments only, and with all 51 of them named.** The generated method has no
  parameter defaults, so every filter NpiData has must appear in the call (as `null`/`false` when unused). That is the
  point: when NpiData adds a filter the call stops compiling, in this one file, instead of shifting positional arguments
  silently. When it breaks after a client upgrade, add the new name with a null/false value. Never switch to positional arguments.
- The client is optional in the gateway constructor (`NpiDataClient? client = null`) so a host without `NpiData:BaseUrl`
  starts; the gateway then answers every call with "NpiData is not configured". The host (`WebsiteApi/Startup`, step 12, written not compiled) registers it with
  `AddNpiDataClient(o => o.BaseUrl = ...)` and Polly retries.
- **Only `NpiDataGateway` is `[ScopedLifetime]`.** `NullNpiDataGateway` (every search succeeds with no results; for tests and
  hosts that deliberately have no NpiData) has no lifetime attribute, because two registrations of one interface means last wins.
- Vendor strings are cut to our column sizes in the gateway's mapping, so nothing NpiData sends can overflow a prospect.
- **Search** (`SourceProspects`, `[QueryMethod]`): validated query model (at least one criterion, radius needs a ZIP, page
  window <= 10,000, page size <= 100), gateway call, then **one batch** lookup of which hits are already prospects (never a
  query per row). `IsAlreadyProspect` is true for a prospect owned by anyone; `ExistingProspectId` is filled only if the caller can see it.
- **Add** (`SourceProspects`, `[CommandMethod]`): the request carries NPIs only; the server re-reads each from NpiData, so a
  client cannot invent clinician details. De-duplicated by NPI across all owners (NPI is unique on `prospect`); the existing
  prospect is reported, not touched. New prospects are owned by the caller, stage `New`, brand optional (must exist and be
  active). If NpiData fails, nothing is saved. One `SaveChangesAsync` for all new rows. At most 50 NPIs per call.
- **Time zone is derived from the practice state** by `UsTimeZones.FromStateCode`, only for states wholly in one zone;
  a state that spans zones (TX, FL, TN, IN, KY, ...) leaves `TimeZoneId` null, and the `CanContact` gate then withholds SMS
  (`TimeZoneUnknown`) until a recruiter sets it. This is deliberate and conservative. Do not "fix" it by guessing the majority zone.
- **The NPPES practice phone is imported only when the recruiter asks** (`ImportPracticePhone`), as a `Practice`-kind
  `Phone` contact point with `Source = Nppes`, not primary, not verified, value normalised to E.164 and the original text kept
  in `EnteredValue`. **There is no label column**: "practice line" is how the UI shows `Kind = Practice` + `Source = Nppes`. A
  phone that does not normalise is skipped without failing the add. It is never texted (the gate enforces that).
- **Saved searches** (`SavedSearchService`): private to the owner (another user's is a 404, scoped in the predicate), at most 25
  per user, criteria validated like a live search (so a saved search can always be run), stored as JSON text with paging
  stripped in the standards §18 serializer options; a row whose JSON no longer reads is logged and shown as an empty search.
  `Run` goes through `ISourcingService.Search`, then stamps `LastRunTimestamp`/`LastResultCount`. Editing clears both stamps.
- `Search`'s `Order` is ignored (NpiData orders by name, or by distance for a radius search); `Search` is passed to NpiData as free text.
- Not built: add-by-NPI-only (without a prior search), CSV import, re-run alerts for saved searches.

## Prospects, consent, suppression and the contact gate

### The CanContact gate (`Features/ContactGate`)

- **`IContactGateService.CanContact(prospectId, channel)` is the single send gate**, with an overload that takes a
  `contactPointId` (the point a queued message is addressed to). The design names one method; both overloads go through one
  private evaluator so there is one set of rules. It returns a `ContactDecisionModel` (`Allowed`, `Reason`,
  `Channel`, `ContactPointId`, `Message`), never a bool; `ContactDecisionReasonConstants` lists the reasons.
- **It takes no caller and does no row-scope check.** The dispatcher and the inbound webhooks run with nobody signed in.
  A caller that does have a user (`ProspectService.GetContactability`) checks visibility first. A prospect that does not
  exist is `EntityNotFoundException`. The gate must never read `_userContextService`.
- **Rules, in the order checked; the first failure is the reason:**
  1. channel is SMS or email, else `UnsupportedChannel` (phone calls do not pass the gate; they are logged as activities,
     and a call to a practice line may be logged);
  2. stage is not `DoNotContact`;
  3. a contact point of the right type exists (phone for SMS, email for email) and is active;
  4. SMS is never sent to a `Practice`-kind point (`PracticeLineNotTextable`);
  5. the value is not on the suppression list (`Suppressed`; beats consent);
  6. a granted, un-withdrawn consent record exists for that contact point **and that channel** (`NoConsent` /
     `ConsentWithdrawn`; a `Pending` record is `NoConsent`);
  7. SMS only: the prospect's time zone is a known IANA zone (`TimeZoneUnknown`) and local time is 08:00 to 20:59 there
     (`QuietHours`). **Email is not subject to quiet hours**, and a missing zone does not block email.
- **Every email needs consent**: the gate treats all email as marketing, so there is no "transactional" route round
  consent. That is stricter than the law may require; it is the conservative reading and a question for counsel
  (`documentation/tech-docs/messaging.md`). Relaxing it is a product decision, not a refactor.
- **Which point:** with no `contactPointId`, candidates are the prospect's points of the right type ordered personal before
  practice, then primary, then oldest. The first that passes is used, so a suppressed primary falls back to a consented
  second number. If none passes, the answer is the refusal for the first (best) candidate. With a `contactPointId` only
  that point is considered (a point that is not this prospect's, or the wrong type for the channel, is `NoContactPoint`).
- Suppression is matched on **(type, normalised value)** exactly; consent on **(contact point, channel)**.
  "Now" is `_dateService.CurrentDate` (UTC), converted with the tz database (`QuietHours` in Infrastructure), so daylight
  saving is the database's problem. 21:00 itself is quiet (a window stricter than the TCPA's, deliberately).
- Messages in decisions never contain the address or number.
- **The gate is not a substitute for the dispatcher re-checking at send time.** Step 9 must call it again when it sends,
  not only when it queues.

### Prospects (`Features/Prospect`)

- Every read and write starts from `IAccessService.VisibleProspects`; outside the scope is a 404. The list's filters
  (stage, owner, state) and search (`FirstName`, `LastName`, via `WhereSearchCi`) can only narrow it.
- `Create`: owner is the caller unless the caller holds `ViewTeamProspects` or `ViewAllProspects` (team lead, admin) and
  names another active, non-viewer user; a team lead is limited to their own team. Stage starts at `New`. NPI is optional,
  ten digits, unique (`EntityExistsException`). If no time zone is given it is derived from the state
  (`UsTimeZones.FromStateCode`, single-zone states only); otherwise it stays null and **SMS is withheld**.
- `Update` changes the typed fields only. **NPI, owner and stage are not editable there**: the NPI identifies the clinician in
  NpiData; the owner moves by `Reassign`; the stage by `ChangeStage`.
- `ChangeStage`: `HandedOff` is never set by hand (it is the hand-off's, step 11), and a handed-off prospect's stage is not
  changed by hand. **Moving to `DoNotContact` also writes a suppression for every contact point of the prospect** (active or
  not, skipping ones already suppressed; reason Manual, detail from the request) in the same save, so the block follows the
  person if they are sourced again. **Leaving `DoNotContact` needs `ManageSuppression` (Admin)** and does not remove the
  suppressions or restore consent; an admin deletes the suppressions separately.
- `Reassign` needs `EditProspects` plus the team or all view permission, and the same owner rules as `Create`.
- `Find` returns the contact points by calling `IContactPointService.Get`, so each carries its suppression flag; that
  repeats the seat read and the visibility check, accepted to keep one rule in one place.
- Not built: delete or archive a prospect (a prospect is only ever moved to a stage), merge of duplicates, bulk actions, export,
  the activity timeline (step 10).

### Contact points (`Features/ContactPoint`)

- Values are normalised through `ContactValueNormalizer` (E.164 phone, trimmed lower-case email); a value that does not
  normalise is refused. `EnteredValue` keeps what was typed. Unique per prospect on (type, value).
- **There is no delete.** Consent records and messages point at a contact point; mark a bad one inactive. The value cannot be
  edited either: a different number is a different contact point, because consent and suppression belong to the value.
- Primary is per prospect and type; the first point of a type becomes primary, and making another primary clears the old one
  in the same save. An inactive point cannot be primary. `Source` on create is only `Entered` or `ProvidedByProspect`; `Nppes`
  is written by sourcing alone.
- Adding a value that is already suppressed is allowed and flagged (`IsSuppressed`), not refused.
- `Get` is an unpaged list built by hand (`ToListAsync` then `ToListModel`) rather than `Mapper(...).ToListModel(_context)`,
  because the suppression flag is a batch lookup for the whole list.

### Consent (`Features/Consent`)

- Per contact point **and channel**. A grant and its withdrawal are the same row (`WithdrawnTimestamp`, status, reason); nothing
  is deleted or overwritten, and a new grant after a withdrawal is a new row.
- `Record` is refused when: the stage is `DoNotContact`; the channel does not fit the point (SMS needs a phone, email an
  email); it is SMS consent on a `Practice` point; the point is inactive; the value is suppressed; an active grant already
  exists for that point and channel. The wording shown is required (max 4000) and the recruiter's id is kept in
  `CapturedByUserId`. **The consent timestamp is when it was recorded**, not back-datable; put the real date in the evidence reference.
- `Withdraw` is always allowed (also for a do-not-contact prospect) unless already withdrawn.
- Needs `ManageConsent` to write; reading needs only visibility of the prospect (a viewer can read).

### Suppression (`Features/Suppression`)

- Admin only (`ManageSuppression`). Keyed by (type, normalised value), not by prospect. The reasons a person may choose are
  Manual, OptOut, Unsubscribed and Complaint; `Bounced` is the system's.
- **Delete needs `ManageSettings` as well.** Today only Admin has both, so it changes nothing; it is there so a role that is
  later allowed to add entries does not silently get to lift them.
- The system adds suppressions itself with no caller: the prospect service on `DoNotContact` today; the STOP, unsubscribe and
  bounce handlers in later steps will write rows directly.

## Activity log and follow-ups

- **`Activity` is the contact log and is append-only.** People log **calls, notes and meetings** (`ActivityService.Log`, needs
  `LogActivity`); `Log` refuses an email or text type (and `Unknown`), so the timeline can never show a message that did not go
  through the pipeline. Emails and texts are written by the messaging pipeline with `message.ToActivity(now, outcome)`
  (`Features/Activity/Utilities/Extensions.cs`) in the same `SaveChangesAsync` as the message, with `LoggedByUserId` null. That
  is the rule "every message also writes an activity", and it covers blocked and failed messages too (the outcome says so).
- The only edit is `CorrectNote` (a note a person logged: type Note, `LoggedByUserId` set, no `MessageId`). Nothing is deleted.
- A call needs a direction; a note or meeting must have none; at least one of subject, body or outcome is required; duration is
  0 to 86,400 seconds and not for a note; `OccurredTimestamp` defaults to now and may not be more than 5 minutes ahead.
- `LoggedByUserId` is a bare id (no foreign key), so the timeline's `LoggedByName` comes from one batch lookup per page through
  the `Mapper(query, actionAsync, mapper)` overload.
- Reading needs only visibility of the prospect; **logging a call does not move the prospect's stage** (a recruiter decision).
- **Follow-ups are scoped by the prospect's visibility** (`VisibleProspects`), with no second rule about assignees: a team lead
  sees the team's tasks, a recruiter the tasks on their own prospects, anything else is a 404. With no filters the list is the
  caller's **own assignments**; with a `ProspectId` it is every visible task on that prospect. Filters only narrow.
- **"Today" is the caller's day.** `LocalDay.BoundsUtc(caller.TimeZoneId, now)`: due today = start of today (inclusive) to start
  of tomorrow (exclusive) in the caller's zone; overdue = open and due before the start of today. The two never overlap. An
  unknown zone falls back to UTC.
- Assigning a task to someone else follows the prospect-owner rules (team or all view permission; active, not a viewer; a team
  lead only within their team). The check is duplicated from `ProspectService.ResolveOwner` on purpose until a third call site exists.
- `Update` on a done task is refused (reopen first); `Complete`/`Reopen` are idempotent. Reads need visibility; writes need `ManageFollowUps`.
- A follow-up the **system** creates (a reply stops a sequence, step 10) is written directly with no caller; there is no service method for it.
- `FollowUpTaskViewConstants` (Domain.Types) is a query filter, not a stored value.
- Not built: delete of a follow-up or activity, recurring tasks, reminders/notifications, an activity feed across prospects.

## Templates, sequences and enrolments

### Message templates (`Features/MessageTemplate`)

- **Merge fields are checked when the template is saved.** The language lives in Infrastructure (`MergeFields`): `{{name}}` tokens
  (case-insensitive, spaces inside the braces ignored), a fixed list (`first_name`, `last_name`, `full_name`, `profession`,
  `specialty`, `city`, `state`, `recruiter_name`, `brand_name`, and the email-only `unsubscribe_url`, `postal_address`), no
  expressions. `WriteMessageTemplateModelBase.Validate()` rejects unknown fields, stray `{{`/`}}`, and email-only fields in a text
  message, for both subject and body. A stored template therefore always renders. Adding a field = add it to `MergeFields.All`
  **and** to `MergeValueBuilder` in the same change.
- A missing prospect value renders as the field's **fallback** ("there", "your area", ...), never an empty hole and never a failure.
  Values are data: a value containing `{{x}}` is not expanded, and control characters become spaces. An email subject is rendered
  single-line (`RenderSingleLine`), so a prospect's name cannot inject a header.
- An email needs a subject; a text message has none and is at most 1,600 characters (Twilio's limit, from memory, unverified);
  an email body at most 20,000. Names are unique (checked in the service; the database index is not unique).
- **The channel is fixed after creation** (a sequence step is for one channel). **No delete**: steps and messages point at templates,
  so a template is switched off (`IsActive`), which is refused while a step of an *active* sequence uses it (the message names the sequence).
- Reading needs `ViewTemplates`, writing `ManageTemplates` (team lead, admin). `Preview` renders unsaved text with a visible
  prospect's values or the documented samples; it shows the template text only, **not** the unsubscribe footer step 9 adds.

### Sequences (`Features/Sequence`)

- Steps are written as a whole list and **numbered by position** (1..n, at most 10). Each step's template must exist, be active and be
  for the step's channel; delay 0 to 2,160 hours (90 days); window start 0-23, end 1-24, end after start. **A text step's window must lie
  inside 08:00 to 21:00** (`QuietHours`), because a step that could never pass the contact gate should not be savable.
- **A used sequence is frozen.** `ReplaceSteps` is refused while any enrolment is running (Active or Paused) or any message was ever
  sent from the sequence (`SequenceModel.CanEditSteps` says which); to change a used sequence, switch it off and make a new one.
  It updates steps in place by number and removes only the extras (a delete and re-insert of one number in one save would trip the
  unique index). **There is no "copy sequence" yet.**
- `IsActive = false` **pauses dispatch** (the dispatcher skips it); enrolments keep their place. Switching on needs at least one step
  and active templates. Write needs `ManageSequences` and the sequence's owner or an Admin; read needs `ViewSequences` and is not
  row-scoped (sequences hold no prospect data). Names are unique.

### Enrolments (`Features/Enrollment`)

- Enrol is bulk (at most 200 ids), validates the sequence once, and reports **per prospect** (`EnrollmentResultModel`): not visible
  ("Prospect not found."), stage Do not contact / Not interested / Handed off, or already Active/Paused in that sequence are refused
  and the rest are enrolled in one save. A finished enrolment may be followed by a new one (the partial unique index only covers Active).
- First `NextSendTimestamp` = enrolment time + step 1's `DelayHours`. **Enrolment does not check consent**: the gate is asked when a step
  is sent, and a step it refuses is recorded as skipped (step 9), so consent obtained later still helps later steps.
- **Remove is recorded as `Completed` with `StoppedReason = "Removed by <name>"`** and no next send: `EnrollmentStatusConstants` has no
  "removed" value, and adding one means changing a stored enum and its database constraint (a migration). Code that means "ran every step"
  must therefore not read Completed alone. If that becomes a problem, add `Removed = 6` with a migration; do not reuse a number.
- Pause keeps the place; Resume makes an overdue `NextSendTimestamp` now (so a step that fell due while paused goes out when the window
  next allows) and leaves a future one alone. All of it is scoped through `VisibleProspects`; changes need `EnrollProspects`.

## Sending

The pipeline, end to end: `SequenceDispatchJob` (every 5 minutes) -> `ISequenceDispatchService.DispatchDueSteps()` ->
`IMessageDeliveryService.Deliver` -> `IContactGateService` (twice) -> `IMessageSenderSelector` -> a sender in `Integrations.Messaging`.
Real versus stub is spelled out in `../../documentation/tech-docs/messaging.md`; the short version: the log-only path is real and
tested, Twilio and SES are real code that has never talked to either provider.

### Delivery (`Features/Message`)

- **`MessageDeliveryService` is the only class that holds a sender**, and a reflection test (`NoCodePathSendsWithoutTheGateTests`) fails if
  another one does. It takes no caller. Order: gate -> send window -> compose -> save a `Queued` row (and lease the enrolment) -> gate
  again for the same contact point -> send -> record the result and an activity. A gate refusal is a `Blocked` row with the reason in
  `ErrorCode`; `QuietHours` is the one refusal that is only "not now" (no row, retry later). Nothing it does throws for a refusal or a
  failed send; a prospect that does not exist is a not-found exception (the dispatcher contains it).
- **The kill switches are read here**, from `MessagingSettings` (`Messaging:SmsEnabled`, `Messaging:EmailEnabled`, separate, default off, parsed
  strictly: only the word `true` turns one on). Off means `IMessageSenderSelector` hands back the log-only sender: the message row is `Sent`
  with provider `LogOnly` and the activity says "Logged, not sent". On means Twilio / the email provider, and a provider that is not
  configured fails every message (`NotConfigured`) instead of quietly falling back. `IMessagingStatusService.GetStatus()` exposes the
  switches to the UI (any signed-in user; yes/no answers and a sentence, no secret).
- **Two saves in one command, on purpose** (standards want one): the `Queued` row and the enrolment lease are saved *before* the provider call, so a
  crash mid-send leaves evidence instead of a message that was sent and forgotten. `Deliver` otherwise leaves its final changes unsaved and the
  caller (the dispatcher) saves them together with the enrolment change. Do not collapse the first save.
- **Composition (`MessageComposer`, pure).** Text: the merge-field body plus `Reply STOP to opt out.` unless the body already says STOP as a word.
  Email: plain text; the postal address (the prospect's brand's, else `Messaging:PostalAddress`) and an unsubscribe link
  (`{PublicBaseUrl}/unsubscribe/{token}`, `UnsubscribeToken` in Infrastructure) are added in a footer unless the template placed them with
  `{{postal_address}}` / `{{unsubscribe_url}}`. No address or no link configured means a `Failed` row (`NoPostalAddress`, `NotConfigured`) and **nothing
  is sent, even by the log-only sender**, so the outbox shows what a real send would be.
- `IMessageService` reads the outbox (`ViewOutbox`, scoped through `VisibleProspects`). Recruiters do not hold `ViewOutbox` in `RolePermissions`
  (team lead, admin and viewer do); that is the step 4 table, not changed here.

### The dispatcher (`Features/SequenceDispatch`)

- `DispatchDueSteps()` is a plain method with no caller. It takes up to `DispatchBatchSize` (default 100) Active enrolments whose
  `NextSendTimestamp` has passed, oldest first, and handles each in its own try/catch (a broken one is counted in `Errors`, left due, and the rest go on).
- **An enrolment advances only when the step was sent or skipped with a recorded reason.** Sent: next step due after its `DelayHours`, or Completed after
  the last. Skipped (gate said no): a `Blocked` message and an activity, then the same advance. A prospect in the Do not contact stage ends the
  enrolment (`StoppedByOptOut`) instead. Not now (send window closed, quiet hours): only the due time moves; no message. Failed: not advanced; retried after 30
  minutes times the failure count; **the third failure of one step pauses the enrolment** with the reason in `StoppedReason` (`Resume` clears it).
- **Idempotent.** The result of a step is saved in one go, so a second run finds nothing due. While a send is in flight the enrolment is leased for 10 minutes. If a run dies
  mid-send, the next run finds the `Queued` row, marks it `Failed`/`Interrupted`, pauses the enrolment ("may or may not have been sent") and does **not**
  send again: at-most-once over a duplicate text. Two processes are covered only by the lease; run one API instance.
- A switched-off sequence or template holds its enrolments (due time pushed an hour at a time) rather than failing them. A step's send window is judged in the
  recipient's zone by `SendWindow` (unknown zone: UTC; weekends not special). The prospect's stage is not changed by a send.
- `RecurringJobs/`: `IRecurringJob`, `RecurringJobBase` (own DI scope per run, one run at a time, never throws) and `SequenceDispatchJob`. The timer is
  `WebsiteApi/HostedServices/RecurringJobWorker`. **Deviation: The design names a `RecurringJobBase` copied from the reference app; that code was not available, so this is a
  minimal substitute built on `BackgroundService` + `PeriodicTimer`. Do not add a scheduler package to replace it without a build in front of you.**

## Inbound webhooks and unsubscribe

`Features/Inbound` turns provider callbacks into rows. The controllers are `WebsiteApi/Controllers/WebhookController` and `UnsubscribeController` (step 12, not compiled): `InboundWebhookService` has three `[CommandMethod]`s a controller calls
with no user (`ReceiveTwilioReply`, `ReceiveTwilioStatus`, `ReceiveSes`), each taking a wire-shaped model (`TwilioWebhookModel` with the signature header, the form fields as a dictionary;
`SnsWebhookModel` with the raw body) and returning a `WebhookResultModel` (an outcome, never details). The signature is checked first; a bad one throws `ForbiddenException` before any read or write, and the controller answers 403 with no body.

- **Nothing is written before the signature checks.** Twilio: `X-Twilio-Signature` over the URL in `MessagingSettings.Twilio.InboundUrl` / `StatusCallbackUrl` (never the request's own URL, a proxy changes it). SES: `ISnsMessageVerifier` (certificate, signature, topic ARN). A SNS `SubscriptionConfirmation` is confirmed only after verification.
- **Replies.** The sender is matched by normalised phone/email to contact points (the same number on two prospects matches both). An inbound `Message` (`Direction=Inbound`, `Status=Received`, `ReceivedTimestamp`) is stored once (unique provider id), plus an inbound activity (`message.ToActivity`). Each Active/Paused enrolment of a matching prospect becomes `StoppedByReply` (`NextSendTimestamp` null, `CompletedTimestamp` set) and the owner gets one follow-up task. Whole-message STOP/UNSUBSCRIBE/CANCEL/END/QUIT/STOPALL goes to `OptOutService` instead: consent withdrawn, suppression added, every enrolment for the number `StoppedByOptOut`, same save.
- **Delivery status** matches the outbound message by `ProviderMessageId`. `DeliveryStatusRules.Advances` only moves Queued -> Sent -> Delivered/Failed forward, so a replay or an out-of-order callback changes nothing (`Duplicate`). A hard bounce, a complaint, or Twilio error 21610 go through `OptOutService` too.
- **Unknown sender.** Recorded as a suppression if it was a STOP, otherwise only logged. **Deviation:** `message.prospect_id` is required, so an unknown sender's message cannot be stored. Allowing it needs a migration making that column nullable; not done.
- `UnsubscribeService.Get(token)` changes nothing and says the same for any token. `Execute(token)` (GET-confirm then POST, and the one-click POST) verifies with `UnsubscribeToken.TryVerify`, withdraws email consent and suppresses the address in one save, and gives **the same answer for a bad token, an unknown contact point, a phone-type point or no configured key**. A repeat is a no-op. Sequences and text consent are untouched.
- `OptOutService.Apply` (renamed from `OptOut` in step 13: a method may not repeat its service's noun, standards section 8) leaves everything **unsaved**; the caller saves once.

## Hand-off to HireHub

`Features/Handoff/Services/HandoffService`: `HandOff(prospectId)` and `Retry(prospectId)` are `[CommandMethod]`s, `Get(prospectId)` a `[QueryMethod]`. Needs `HandOffProspects`
(recruiter and team lead have it; a viewer does not) and a prospect the caller can edit (`IAccessService.LoadProspect`: another recruiter's prospect is a 404). The push itself is in
`Integrations.Hirehub` (see its AGENTS.md); this layer only queues it.

- **Refused with a plain message:** Do not contact stage; no active **personal** email (HireHub requires one; never invented; a practice address does not count).
- **One save:** stage -> `HandedOff` (+ timestamp), Active/Paused enrolments -> `Completed` with reason "Handed off to HireHub" (the contact gate has no HandedOff rule, so without this a sequence would keep sending), a `handoff` row `Queued`, a Note activity.
- **No message is sent** by the hand-off or by the sync that follows. Consent is not copied to HireHub and is not touched.
- **Idempotent:** handing off a prospect already HandedOff with a row returns the row unchanged (no second row, no second note). `Retry` re-queues a Failed one (attempts reset); anything else is returned as it is.
- **One row per prospect** (the latest by `HandedOffTimestamp` is used; there is no unique index). If a prospect was moved out of HandedOff by an admin path and handed off again, the same row is re-queued.
- `ProspectService.ChangeStage` refuses to set or leave `HandedOff` by hand (step 6/7); only this service sets it.
- `RecurringJobs/HandoffSyncJob` calls `IHirehubHandoffSyncService.SyncQueued(now)` every `Hirehub:SyncIntervalMinutes`; off by default (`Hirehub:Enabled`), in which case rows wait as Queued.

## Conventions specific to this layer

- Services are `[ScopedLifetime]`, classic constructors, `IServiceConfiguration` first, interface and class in one file,
  bare verb method names, `[QueryMethod]`/`[CommandMethod]` on whatever a controller will call, `Validate()` first,
  one `SaveChangesAsync()`, "now" from `_dateService.CurrentDate`.
- **`_context.X.Add(...)` is used for inserts, not `DbSet.AddItem(...)`** (standards §12 shows `AddItem`). No
  reference repo calls `AddItem` and its signature could not be confirmed without a compiler, so the call that
  the reference app uses is used here. Do not "fix" this to `AddItem` without a build in front of you.
- **No `using var _ = _context.ReadSecondary();`**: this platform has no read replica (standards §11 says "where one exists").
- `IServiceConfiguration`, `ServiceConfiguration`, `ServiceBase` and `UserContextModel` are separate files, as the
  standard's layout shows; the reference app keeps them in one `ServiceBase.cs`. Same types.

## Known gaps / verification status

- **Nothing here has been compiled, restored or run** (no .NET SDK was available).
  Every name was checked against the reference app, HireHub or the `Nullref.Common` source by eye. The most likely build
  errors: a missing `using` for an extension method, and the CQRS generator's expectations of the interfaces.
- `DbExtensions` and `BrandResolver` are never exercised by a test against PostgreSQL; the in-memory provider does not
  run `ILike`/`Collate`.
- The NpiData gateway has never talked to a real NpiData. The mapping of `NpiSearchCriteria` onto the 51 named parameters is
  covered by no test (a fake `IProviderClient` would be needed); the compiler checks the names, nothing checks that
  `stateFilter` really receives the states. The unreachable-server tests make a real connection attempt to `127.0.0.1:1`.
- `= ANY` lookups of NPIs (`npis.Contains(x.Npi)`) against a column with the nondeterministic ICU collation have only run on
  the in-memory provider. Equality is expected to work on PostgreSQL (only `LIKE` is refused), but that is unverified.
- **The contact gate has only run on the in-memory provider.** The quiet-hours maths uses NodaTime's tz database and is covered
  by pure tests, but the suppression and consent lookups (`values.Contains(x.NormalizedValue)` and `ids.Contains(...)`, which
  become `= ANY(...)`) are unproven against the nondeterministic ICU collation on PostgreSQL.
- **`ApplySearch()` was a no-op in the pinned packages (found by E2E, 2026-10-25): searching returned everything.** Prospect, User and Suppression
  list services now use `DbExtensions.WhereSearchCi` (every whitespace-separated word must appear in at least one selected column, case-insensitive).
  Use it for new searchable lists. The underlying cause is in `Nullref.Common.EFFunctional`.
- **`BrandResolver` gotcha:** `Resolve(Guid? id)` once called `Resolve(id.Value)`, which bound to the override of itself and recursed until the API
  crashed. An `override` is not an overload candidate for the base's call; both overloads go through the private `Find`. Covered by `BrandResolverTests`.
- Older note on `ApplySearch` (now superseded): it depends on `[IncludeFullTextSearch]` (the `Nullref.Common.EFFunctional`
  one) on the entity columns and `[Searchable]` on the model. No test proves a search term filters, because the in-memory
  provider cannot run what it translates to. **No migration was added for the attribute**; if the package turns it into a
  schema change (an index or generated column), `dotnet ef migrations add` will say so.
- `ToPagedModel()` is called without a count cacher (the standard's shape); the reference app passes one for large tables.
- A duplicate-NPI insert race (two recruiters adding the same NPI at once) is caught by the unique index and surfaces as a
  database error, not `EntityExistsException`. The same holds for two concurrent contact points with one value.
- **Step 7 is uncompiled and has only run on the in-memory provider.** `FollowUpTaskService.Visible` filters tasks with `visibleProspectIds.Contains(x.ProspectId)` where the right side is an `IQueryable<Guid>` (an `IN (subquery)`), and `ActivityService.Get` uses the `Mapper(query, actionAsync, mapper)` overload; neither has met PostgreSQL. No test proves `ApplySort` orders by `OccurredTimestamp`/`DueTimestamp` on a real database (the in-memory provider does order them).
- **Step 8 is uncompiled and has only run on the in-memory provider.** `WhereAnyMatch(query.BrandFilter, x => x.BrandId)` uses the nullable-selector overload (a `List<Guid>` against a `Guid?` column), `WhereContainsCi(Search, x => x.Name)` is PostgreSQL-only (the in-memory provider cannot run it, so no test searches by name), and the sequence/enrolment page counts use `GroupBy` projections that only the in-memory provider has run.
- **Step 9 is uncompiled and has only run on the in-memory provider, with fake senders.** Never run against Twilio or SES (see `Integrations.Messaging/AGENTS.md`).
  The dispatcher's due-enrolment query (`Status == Active && NextSendTimestamp <= now`, ordered, `Take`) and the failure count have not met PostgreSQL.
  The two-save delivery, the lease and the Interrupted recovery are reasoned and unit-tested, not exercised under a real crash. A2P 10DLC registration is not done.
  Not built: a manual one-off send from the prospect screen, moving a prospect from New to Contacted on a send, per-weekday send windows, START/HELP replies. (The delivery-status path and the unsubscribe logic arrived in step 10, below.)
- **Step 11 is uncompiled and has only run on the in-memory provider, against a fake gateway.** The sync's due-row query (`Queued` or `Failed` with a retry window) and the `Include(Prospect).ThenInclude(ContactPointList)` have not met PostgreSQL. The real `HirehubGateway` has no test. Not built: unlinking or withdrawing a candidate in HireHub, an admin screen for the token, pulling anything back from HireHub.
- No user or team management service exists (`ManageUsers`/`ManageTeams` are permissions only), so a team lead cannot yet be
  given a team through the API.
- The host (`WebsiteApi/Startup`, step 12) registers `JwtSettings` (singleton), `UserContextModel` + `IUserContextService` (one shared
  instance), `IDateService` (`DateService`), `ICacheProvider` and `DataContext` (written, not compiled).
