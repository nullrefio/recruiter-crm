# AGENTS.md

## What this is

The REST API (ASP.NET Core, v1, Swagger, MediatR) on port **6270**, including the anonymous, signature-verified, rate-limited
provider webhook endpoints and the unsubscribe page. `Program` + `Startup` hosting model as in
The reference app. **Written without a .NET SDK: nothing here has been compiled or run** (see Known gaps).

## Layout

```
Program.cs                      Serilog bootstrap, en-US culture, WebApplication.CreateBuilder, Startup; the "seed-first-admin" command
Startup.cs                      ConfigureServices (JSON/NodaTime, CORS, forwarded headers, DataContext, user context, JWT, NpiData client,
                                InstallServicesAllAssemblies) and Configure (the middleware order)
Commands/SeedFirstAdminCommand  the explicit operator command that creates the first admin (see below)
Controllers/                    AppControllerBase, DefaultApiResponses, ValidationResponseModels, one controller per resource;
  Prospect/                     nested resources of a prospect (contact point, consent, activity, hand-off, follow-up create)
  Sequence/                     SequenceEnrollmentController (enrol)
Attributes/                     HasPermission, HasPermissionSkipValidate, NoErrorBody
Exceptions/                     BadRequestException, ExceptionHandlerMiddleware (+ UseExceptionHandler extension)
Middleware/                     UserContextMiddleware, SecurityHeadersMiddleware
Pages/UnsubscribePage.cs        the two tiny HTML pages behind /unsubscribe/{token}
ServiceInstallers/              MediatRInstaller, SwaggerInstaller, RateLimiterInstaller, RecurringJobInstaller
HostedServices/RecurringJobWorker.cs   BackgroundService: one PeriodicTimer loop per IRecurringJob
Properties/launchSettings.json  http://localhost:6270
appsettings.json                Serilog, Jwt, Cors, ForwardedHeaders, RateLimiting, NpiData, Messaging (kill switches off), Hirehub (off), RecurringJobs
GlobalUsings.cs
```

## Running it

```
# needs: ConnectionStrings__Default, Jwt__SigningKey (>= 32 characters). Development with no connection string boots on an
# empty in-memory database so Swagger can be browsed; every other environment refuses to start without a connection string.
dotnet run --project Nullref.RecruiterCrm.WebsiteApi          # http://localhost:6270, Swagger UI at /api/swagger (Development only)

# once, on an empty database, after the migration runner has created the schema:
#   SeedAdmin__Email, SeedAdmin__Password, SeedAdmin__FirstName, SeedAdmin__LastName   (environment variables; optional SeedAdmin__TimeZoneId)
dotnet run --project Nullref.RecruiterCrm.WebsiteApi -- seed-first-admin
```

`appsettings.json` carries **no secret**. For local work put a git-ignored `appsettings.Development.json` beside it (or user secrets / environment
variables) with `ConnectionStrings:Default` and `Jwt:SigningKey`. **None is committed** (the reference app commits a development key; this repo does
not, so a clone cannot boot with a known signing key by accident).

**Run exactly one API instance.** The dispatcher's guard against a double send is a ten-minute lease, not a lock, and `RecurringJobWorker` runs
inside the API process (`RecurringJobs:Enabled=false` turns the timers off for a request-only host).

### The first administrator (`seed-first-admin`)

Decision: **an explicit command, never an endpoint and never startup code.** `SetupService.SeedFirstAdmin` is guarded by an "is `app_user`
empty" check, but that check and the insert are not atomic and an anonymous endpoint would be a race anyone on the network could win on a fresh
deployment. As a command run by whoever holds the deployment's environment there is no such window, and standards appendix A forbids seeding from API
startup. The command builds the host (same configuration, same database) but never starts it, so it serves nothing and runs no recurring job. The
password comes from the environment, not the command line, and is never logged. Exit codes: 0 created, 2 users already exist, 3 details refused, 1 other.
It does not create teams, other users or demo data (the MockData harness, step 14, does that; demo logins are in `Nullref.RecruiterCrm.MockData/AGENTS.md`).

## Middleware order (`Startup.Configure`)

`UseForwardedHeaders` -> `UseSerilogRequestLogging` (the `/unsubscribe` path is never request-logged: it carries a token) -> `UseSecurityHeaders` ->
Swagger + developer exception page (Development) or HSTS -> `ConfigureExceptionHandler` -> `UseCors` -> `UseRateLimiter` -> `UseAuthentication` ->
`UseUserContext` -> `UseAuthorization` -> `MapControllers`. The exception handler sits after the developer page, as the standard requires.

## Routes and permissions

Every route below is under `/api/v1/` except `/unsubscribe/...`. "Any view-prospects permission" means
`[HasPermission(ViewOwnProspects, ViewTeamProspects, ViewAllProspects)]` (OR); every role holds at least `ViewOwnProspects`, so for reads it
means "any active seat", and the **service applies the row scope** (own / team / all) and answers 404 for a row outside it. Route ids are
`:guid`; bodies are JSON unless noted; enums are names on the wire; list endpoints take the query model as query-string parameters.
`Create...` actions answer **201** with the new resource, `Update...`/`Execute...` 200 with the resource, `Delete...` and
`UpdateNoReturnPassword` 204. Errors: 401 no/invalid token, 403 role lacks the permission or the seat is deactivated, 404 not found or not
visible, 409 already exists / in use, 422 validation (field errors in `errors`), 423 invalid token (sign in again), 429 rate limited.

| Verb | Path | Action | Permission |
|---|---|---|---|
| `POST` | `/api/v1/auth/login` | `Auth.ExecuteLogin` | anonymous |
| `GET` | `/api/v1/auth/me` | `Auth.GetMe` | any signed-in user |
| `PUT` | `/api/v1/auth/password` | `Auth.UpdateNoReturnPassword` | any signed-in user |
| `GET` | `/api/v1/enrollment` | `Enrollment.Get` | ViewSequences |
| `GET` | `/api/v1/enrollment/{enrollmentId:guid}` | `Enrollment.GetEnrollment` | ViewSequences |
| `POST` | `/api/v1/enrollment/{enrollmentId:guid}/pause` | `Enrollment.ExecutePause` | EnrollProspects |
| `POST` | `/api/v1/enrollment/{enrollmentId:guid}/resume` | `Enrollment.ExecuteResume` | EnrollProspects |
| `POST` | `/api/v1/enrollment/{enrollmentId:guid}/remove` | `Enrollment.ExecuteRemove` | EnrollProspects |
| `GET` | `/api/v1/follow-up` | `FollowUp.Get` | any view-prospects permission (all roles) |
| `GET` | `/api/v1/follow-up/summary` | `FollowUp.GetSummary` | any view-prospects permission (all roles) |
| `GET` | `/api/v1/follow-up/{followUpTaskId:guid}` | `FollowUp.GetFollowUp` | any view-prospects permission (all roles) |
| `PUT` | `/api/v1/follow-up/{followUpTaskId:guid}` | `FollowUp.Update` | ManageFollowUps |
| `POST` | `/api/v1/follow-up/{followUpTaskId:guid}/complete` | `FollowUp.ExecuteComplete` | ManageFollowUps |
| `POST` | `/api/v1/follow-up/{followUpTaskId:guid}/reopen` | `FollowUp.ExecuteReopen` | ManageFollowUps |
| `GET` | `/api/v1/message` | `Message.Get` | ViewOutbox |
| `GET` | `/api/v1/message/{messageId:guid}` | `Message.GetMessage` | ViewOutbox |
| `GET` | `/api/v1/message-template` | `MessageTemplate.Get` | ViewTemplates |
| `GET` | `/api/v1/message-template/merge-field` | `MessageTemplate.GetMergeFields` | ViewTemplates |
| `GET` | `/api/v1/message-template/{messageTemplateId:guid}` | `MessageTemplate.GetMessageTemplate` | ViewTemplates |
| `POST` | `/api/v1/message-template/preview` | `MessageTemplate.ExecutePreview` | ViewTemplates |
| `POST` | `/api/v1/message-template` | `MessageTemplate.Create` | ManageTemplates |
| `PUT` | `/api/v1/message-template/{messageTemplateId:guid}` | `MessageTemplate.Update` | ManageTemplates |
| `GET` | `/api/v1/messaging-status` | `MessagingStatus.Get` | any signed-in user |
| `GET` | `/api/v1/prospect/{prospectId:guid}/activity` | `ProspectActivity.Get` | any view-prospects permission (all roles) |
| `POST` | `/api/v1/prospect/{prospectId:guid}/activity` | `ProspectActivity.Create` | LogActivity |
| `PUT` | `/api/v1/prospect/{prospectId:guid}/activity/{activityId:guid}/note` | `ProspectActivity.UpdateNote` | LogActivity |
| `GET` | `/api/v1/prospect/{prospectId:guid}/consent` | `ProspectConsent.Get` | any view-prospects permission (all roles) |
| `POST` | `/api/v1/prospect/{prospectId:guid}/consent` | `ProspectConsent.Create` | ManageConsent |
| `POST` | `/api/v1/prospect/{prospectId:guid}/consent/{consentId:guid}/withdraw` | `ProspectConsent.ExecuteWithdraw` | ManageConsent |
| `GET` | `/api/v1/prospect/{prospectId:guid}/contact-point` | `ProspectContactPoint.Get` | any view-prospects permission (all roles) |
| `POST` | `/api/v1/prospect/{prospectId:guid}/contact-point` | `ProspectContactPoint.Create` | EditProspects |
| `PUT` | `/api/v1/prospect/{prospectId:guid}/contact-point/{contactPointId:guid}` | `ProspectContactPoint.Update` | EditProspects |
| `POST` | `/api/v1/prospect/{prospectId:guid}/follow-up` | `ProspectFollowUp.Create` | ManageFollowUps |
| `GET` | `/api/v1/prospect/{prospectId:guid}/handoff` | `ProspectHandoff.Get` | any view-prospects permission (all roles) |
| `POST` | `/api/v1/prospect/{prospectId:guid}/handoff` | `ProspectHandoff.ExecuteHandOff` | HandOffProspects |
| `POST` | `/api/v1/prospect/{prospectId:guid}/handoff/retry` | `ProspectHandoff.ExecuteRetry` | HandOffProspects |
| `GET` | `/api/v1/prospect` | `Prospect.Get` | any view-prospects permission (all roles) |
| `GET` | `/api/v1/prospect/{prospectId:guid}` | `Prospect.GetProspect` | any view-prospects permission (all roles) |
| `POST` | `/api/v1/prospect` | `Prospect.Create` | EditProspects |
| `PUT` | `/api/v1/prospect/{prospectId:guid}` | `Prospect.Update` | EditProspects |
| `PUT` | `/api/v1/prospect/{prospectId:guid}/stage` | `Prospect.UpdateStage` | EditProspects |
| `PUT` | `/api/v1/prospect/{prospectId:guid}/owner` | `Prospect.UpdateOwner` | EditProspects |
| `GET` | `/api/v1/prospect/{prospectId:guid}/contactability` | `Prospect.GetContactability` | any view-prospects permission (all roles) |
| `GET` | `/api/v1/role` | `Role.Get` | ManageUsers |
| `GET` | `/api/v1/saved-search` | `SavedSearch.Get` | SourceProspects |
| `GET` | `/api/v1/saved-search/{savedSearchId:guid}` | `SavedSearch.GetSavedSearch` | SourceProspects |
| `POST` | `/api/v1/saved-search` | `SavedSearch.Create` | SourceProspects |
| `PUT` | `/api/v1/saved-search/{savedSearchId:guid}` | `SavedSearch.Update` | SourceProspects |
| `DELETE` | `/api/v1/saved-search/{savedSearchId:guid}` | `SavedSearch.Delete` | SourceProspects |
| `POST` | `/api/v1/saved-search/{savedSearchId:guid}/run` | `SavedSearch.ExecuteRun` | SourceProspects |
| `POST` | `/api/v1/sequence/{sequenceId:guid}/enrollment` | `SequenceEnrollment.Create` | EnrollProspects |
| `GET` | `/api/v1/sequence` | `Sequence.Get` | ViewSequences |
| `GET` | `/api/v1/sequence/{sequenceId:guid}` | `Sequence.GetSequence` | ViewSequences |
| `POST` | `/api/v1/sequence` | `Sequence.Create` | ManageSequences |
| `PUT` | `/api/v1/sequence/{sequenceId:guid}` | `Sequence.Update` | ManageSequences |
| `PUT` | `/api/v1/sequence/{sequenceId:guid}/step` | `Sequence.UpdateSteps` | ManageSequences |
| `GET` | `/api/v1/sourcing/search` | `Sourcing.GetSearch` | SourceProspects |
| `POST` | `/api/v1/sourcing/prospect` | `Sourcing.CreateProspects` | SourceProspects |
| `GET` | `/api/v1/suppression` | `Suppression.Get` | ManageSuppression |
| `POST` | `/api/v1/suppression` | `Suppression.Create` | ManageSuppression |
| `DELETE` | `/api/v1/suppression/{suppressionId:guid}` | `Suppression.Delete` | ManageSuppression |
| `GET` | `/api/v1/team` | `Team.Get` | any view-prospects permission (all roles); admin sees all teams, others their own |
| `GET` | `/api/v1/user` | `User.Get` | any view-prospects permission (all roles); admin sees all users, others themselves and their own team |
| `GET` | `/unsubscribe/{token:maxlength(512)}` | `Unsubscribe.GetUnsubscribe` | anonymous |
| `POST` | `/unsubscribe/{token:maxlength(512)}` | `Unsubscribe.ExecuteUnsubscribe` | anonymous |
| `POST` | `/api/v1/webhook/twilio/inbound` | `Webhook.ExecuteTwilioReply` | anonymous |
| `POST` | `/api/v1/webhook/twilio/status` | `Webhook.ExecuteTwilioStatus` | anonymous |
| `POST` | `/api/v1/webhook/ses` | `Webhook.ExecuteSes` | anonymous |

The provider/unsubscribe endpoints (last five rows) are **hidden from Swagger** and so are not in `Website/openapi.json` or the website's
client; the rest are. 68 actions in all (66 at step 12, plus `GET user` and `GET team` in step 13a).

Not exposed because no `[QueryMethod]`/`[CommandMethod]` exists for it (so the website cannot do it yet): creating, editing or deactivating users or teams
(`GET user` and `GET team` are read-only, step 13a), changing the kill switches (configuration only, by design), sending a one-off message
(`SendMessages` is defined, nothing uses it), deleting anything.

## The deliberate exceptions to the controller rules

Standards section 15 says every action has `[HasPermission]` or `[HasPermissionSkipValidate]`, takes only `[FromX, Required]` parameters, and
is one `_mediator.Send`. These are the exceptions and why (the convention tests name them as filters; do not widen them):

- **`AuthController.ExecuteLogin`** is `[AllowAnonymous]` + `[HasPermissionSkipValidate]` + `[EnableRateLimiting("login")]` (10 a minute per address by
  default). `GetMe`, `UpdateNoReturnPassword` and `MessagingStatusController.Get` are `[HasPermissionSkipValidate]` and authenticated: any active
  seat may call them, whatever its role.
- **`WebhookController`** (three actions) and **`UnsubscribeController`** (two) are `[AllowAnonymous]` + `[HasPermissionSkipValidate]` +
  `[EnableRateLimiting]`, `[ApiExplorerSettings(IgnoreApi = true)]`. The webhooks also carry `[NoErrorBody]` and a request-size limit, take **no
  parameters** (they read the raw form / body, because the provider's signature covers exactly what was posted) and call
  the service whose first act is the signature check. Anonymous actions are marked on the action, never on the class (ASP0026).
  - `POST /api/v1/webhook/twilio/inbound` -> `InboundWebhookService.ReceiveTwilioReply`; `.../twilio/status` -> `ReceiveTwilioStatus`. Builds
    `TwilioWebhookModel` from **every** `Request.Form` field and the `X-Twilio-Signature` header. The signed URL is the **configured**
    `Messaging:Twilio:InboundUrl` / `StatusCallbackUrl`, never the request's, so those settings must equal the public URL Twilio calls
    character for character (scheme, host, port, path). Answers 200 with `<Response/>` (`text/xml`, no automatic reply). Not a form ->
    400; a bad, missing or unconfigured signature -> `ForbiddenException` -> **403 with no body**.
  - `POST /api/v1/webhook/ses` -> `ReceiveSes`. Reads the raw `text/plain` (or JSON) body as a string (SNS posts JSON labelled text/plain); size
    limit `SnsMessageVerifier.MaxBodyLength` x 4 bytes, and the model caps the characters. 200 with an empty body; 403 with no body when
    the SNS signature or topic fails.
  - `GET /unsubscribe/{token}` -> `UnsubscribeService.Get` (an HTML page with a Unsubscribe button; **changes nothing**) and
    `POST /unsubscribe/{token}` -> `Execute` (the button, and the RFC 8058 one-click post; form-encoded, no cookie, no CSRF token). Always
    200 with the same text for a good, bad or repeated token. Outside `/api` because the link in every email is
    `{Messaging:PublicBaseUrl}/unsubscribe/{token}`; `AssumeDefaultVersionWhenUnspecified` is on only so this unversioned route still resolves to v1.
  - Rate limits (per remote address, per minute, `RateLimiterInstaller`): policy `webhooks` = `Messaging:WebhookRateLimitPerMinute` (120),
    policy `unsubscribe` = `Messaging:UnsubscribeRateLimitPerMinute` (30), policy `login` = `RateLimiting:LoginPermitLimit` (10), plus a global
    limiter `RateLimiting:PermitLimit` (300 / 60 s). Over the limit: 429.
  - **Behind a proxy** the address is `X-Forwarded-For`, which `UseForwardedHeaders` honours only from `ForwardedHeaders:KnownProxies` (and
    loopback). With the proxy not listed every caller shares the proxy's address, so one partition: that fails safe (over-limiting), but list the
    proxy's address at deploy time. Trusting any sender was rejected: a caller could then pick its own address.
- **Hand-off** is `ProspectHandoffController`: `POST .../handoff` and `.../handoff/retry` need `HandOffProspects`; **`GET .../handoff` needs
  only a view permission**, because the service lets any caller who can see the prospect read it (the hand-off design asked for
  `HandOffProspects` on all three; the viewer role can see a prospect's status but not hand it off, so the stricter attribute would have hidden it).
- Hiding vs. refusing: a resource outside the caller's scope is **404**, never 403, so ids are not an oracle.

## What the settings do

| Setting | Meaning |
|---|---|
| `ConnectionStrings:Default` | PostgreSQL (database `crm`). Required outside Development. |
| `Jwt:Issuer / Audience / SigningKey / ExpirationDays` | Issuer and audience and a key of at least 32 characters are required; the API refuses to start without them (an empty audience would 401 every request after a good login). Default expiry 7 days. |
| `Cors:AllowedOrigins` | Origins allowed from a browser (default the website on 5714). Empty = none. |
| `ForwardedHeaders:KnownProxies` | Addresses of reverse proxies whose `X-Forwarded-For` is believed. |
| `RateLimiting:*` | Global limiter and the login limit. |
| `NpiData:BaseUrl` | The NpiData API host. Empty: the API starts and every search answers "NpiData is not configured". |
| `Messaging:*` | See `Infrastructure/MessagingSettings`. `SmsEnabled` and `EmailEnabled` are **false** (the log-only sender); secrets (`Twilio:AuthToken`, `Email:SecretAccessKey`, `UnsubscribeSigningKey`) are empty in the file and come from the environment. |
| `Hirehub:*` | Off by default (`Enabled=false`); queued hand-offs wait. |
| `RecurringJobs:Enabled` | False turns the dispatch and hand-off timers off. |
| `SeedAdmin:*` | Only read by `seed-first-admin`. |

## Where this deliberately deviates (do not fix these back)

- **The API host does not use `StandardConfig`** (standards section 20; the design says to). `StandardConfig` clears the configuration sources, which also
  discards what `WebApplicationFactory` injects for the integration tests; the reference app makes the same call. The console runnables still use it. Secrets still come
  from environment variables and nothing secret is committed.
- **`AppControllerBase` takes `ILoggerFactory` and `IMediator` with a classic constructor** (the standard's shape; the reference app drops the logger and uses a primary constructor).
- **`Create` actions return 201 through `CreatedBody`** (a `StatusCode(201, body)`) rather than `CreatedAtAction`, which needs a read route per resource.
- **`ExceptionHandlerMiddleware` differs from the reference app in three ways**: it looks the framework's error title up with `TryGetValue` (the default map has no entry for 423 or 413, so the
  indexer would throw inside the handler and turn them into 500s); it maps `BadHttpRequestException` to its own status and `InvalidDataException` (an unparseable form) to 400; and it writes no body when the endpoint carries `[NoErrorBody]`.
- **No Polly retries** on the NpiData `HttpClient` (the standard lists them as framework glue): the package is not pinned in this repo, the gateway never throws, and a failed search is shown to the user, who can retry.
- **`Include<>` in `InstallServicesAllAssemblies` is belt and braces**: the package ignores the list and scans every `Nullref.*` assembly loaded in the app domain (loading referenced ones), so a test project assembly loaded into the same process is scanned too.
- **No `NodaTimeModelBinderProvider`**: it exists in no reference repo and no query model binds a NodaTime value.
- The three provider endpoints and the two unsubscribe actions are not in the OpenAPI contract (see above).

## Known gaps / verification status

- **Nothing here has been compiled, restored or run** (no .NET SDK was available). Every API name was checked against the copied the reference app code, the
  reference packages' source under `C:\code\Nullref.Common` and the generator's source (`C:\code\Nullref.CommandQueryGenerator`), not against a compiler.
  The most likely first-build failures: a generated request type whose name or namespace differs from what a controller uses (the rule is in standards
  section 14; the namespace is the service interface's namespace with `Services` replaced by `Commands` / `Queries`, so `ISavedSearchService` lives in `Features.Sourcing.Commands`); `Swashbuckle` rejecting a model it cannot
  describe; an ambiguous `Prospect` / `Sequence` / `Activity` identifier between a namespace and a type.
- **The OpenAPI contract has not been generated** (`Website/openapi.json` does not exist). It must not be hand-written. Once an SDK exists, run from `src/`:
  `dotnet test Nullref.RecruiterCrm.WebsiteApi.Tests -c Debug --filter FullyQualifiedName~ApiSpecTest`. Debug creates the file (and rewrites it when it differs); Release fails with a
  message saying so, which is the honest state until then. Commit it with the website's generated client.
- **Nothing has talked to Twilio, SNS/SES or HireHub through these endpoints.** The signature algorithms are tested in `Integrations.Messaging.Tests` against the production verifiers; the controller
  tests sign with the same code, so a bug common to both would not show.
- `UserContextMiddleware`, `HasPermissionAttribute`, the 401/403/404/422 mapping and the rate limiter are exercised only by the (uncompiled, never run) tests in `WebsiteApi.Tests`.
- The in-memory provider hides PostgreSQL-only behaviour; the controller tests run on it.
- A2P 10DLC registration, TCPA review of the consent wording and every real-provider path are outside this project.

## Duplicate registrations (fixed 2026-12-27)

`Nullref.Common.DependencyInjection` (`InstallServices`) runs its own `ServiceRegistrationInstaller` twice, so every lifetime-attributed
class is registered twice. That made each recurring job run twice and every due message go out twice.
`Startup` calls `RemoveDuplicateRegistrations()` after `InstallServicesAllAssemblies`; keep it until the package is fixed.
Any other host that resolves an `IEnumerable<>` of these services needs the same call.
