# AGENTS.md

## What this is

Everything that needs the real API host: controller integration tests (`*ControllerIT`, each with a 401 test), the anonymous provider webhooks and the unsubscribe
page (reachable without a token, rate-limited, a bad signature is a bare 403), a startup test, the DI resolution test and the OpenAPI checks. step 13. The
unit-level tests of the services, the messaging code and the hand-off live in their own test projects. Test parallelism is turned off (`AssemblyInfo.cs`): every IT
class boots a whole host, and the host binds Serilog's process-wide static logger.

## Layout

```
AssemblyInfo.cs                       [assembly: CollectionBehavior(DisableTestParallelization = true)]
CustomWebApplicationFactory.cs        the real Program/Startup on an InMemory DataContext, a test signing key, rate limits lifted, the cast seeded
TestCast.cs                           who the factory seeds: admin, team lead, recruiter A, recruiter B (other team), viewer; two prospects; contact points
Controllers/IntegrationTestBase.cs    sign in through the real login, Send(), AssertStatus(), AssertRouteExists(), AssertEveryRouteOf()
Controllers/*ControllerIT.cs          one per controller (20 generated-then-extended, including User and Team from step 13a, plus Webhook and Unsubscribe)
ServiceInstallerTests.cs              every registered service resolves; one user-context instance per scope; settings are singletons
StartupTests.cs                       the host builds and reaches its database; the configuration guards (weak key, no audience, no connection string)
SwaggerSpecTests.cs                   the OpenAPI document generates and names the endpoints and enums the website needs
ApiSpecTest.cs                        keeps Website/openapi.json current (Debug writes, Release fails)
HostedServices/RecurringJobWorkerTests.cs   step 9: the job timer loop with fake jobs
GlobalUsings.cs
```

## How the controller tests are built

- **Sign in is real.** `SignIn(email)` posts to `/api/v1/auth/login` as one of the seeded `TestCast` and attaches the bearer token it gets back. The design mentions a
  "test auth handler"; none exists, deliberately: a fake handler would prove the actions are gated but not that the token the API issues is the token it accepts
  (issuer, audience, key, the user-context middleware, the permission read from the database). Do not add one without a reason.
- **Each controller file has the same five parts**, generated from the controller attributes and then extended by hand where a behaviour was worth proving:
  1. `AllRoutes` / `TheRoute_IsOneOfTheControllersRoutes`: each `internal const` route in the file is a route a controller really serves (rename one and this fails, not the website).
  2. `EveryRouteOfTheController_IsListedHere`: the number of actions on the controller equals the number listed, so **a new action must be added to its IT** (and so gets a 401 test).
  3. `Endpoints_Are401ForAnAnonymousCaller`: every non-anonymous route.
  4. `TheGate_RefusesARoleWithoutThePermission`: 403 for each of Viewer / Recruiter / TeamLead that lacks the route's permission (from the role table in `RolePermissions`).
  5. `TheGate_LetsARoleWithThePermissionThrough`: the least and most privileged holder get past the gate (not 401, 403 or 5xx; the ids do not exist, so 404 is expected).
  Parts 4 and 5 are only generated for routes with no body and no required query value: an invalid model is a **400 before the permission filter runs**, so a 403 cannot be asserted without
  a valid body. 403 for body routes is hand-written only where noted below (`POST prospect`, `POST suppression`); the others are covered at service level (the service re-checks the permission) and by the 401 test.
- **Route constants are the tests' own literals**, not the controllers' `internal const`s (the standard says tests build URLs from the controllers' constants). A route is a contract with the website, so a
  rename should fail a test; `AssertRouteExists` checks the literals against the live `IActionDescriptorCollectionProvider` instead of importing them. Change a route => change its IT file.
- Hand-written behaviour: `AuthControllerIT` (token for the right user, 401 for either wrong detail, 400 for nothing, `me` returns the role's permissions, password change: wrong current = 422 naming the field, short new = 400,
  only the new one signs in afterwards), `RoleControllerIT`, `MessagingStatusControllerIT` (kill switches off), `ProspectControllerIT` (row scope for four roles, 404 not 403 outside the scope, create 201 and read back,
  viewer 403 with a valid body, stage change, hand-off by stage is 422), `SuppressionControllerIT` (create/list/delete round trip, recruiter 403).
- **Status codes asserted**: annotation and `IValidatableObject` failures are **400** (the framework's `[ApiController]` filter, before the action); a rule raised inside a service is **422**; not found or out of scope is 404 (standards section 17).

## Webhooks and unsubscribe

`WebhookControllerIT` signs requests with the production `TwilioSignatureVerifier.Compute` and the configured URLs, so: reachable without a token; a signed text from an unknown number is 200 `<Response/>`; a bad, missing, wrong-URL or
tampered signature is 403 **with an empty body**; a signed STOP from the seeded number suppresses it (checked in the database); a JSON body to the Twilio routes is 415; the SES route refuses an unverified body with 403; the three routes
are not in the OpenAPI document. `WebhookRateLimitIT` lowers `Messaging:WebhookRateLimitPerMinute` to 3 and expects 403, 403, 403, 429, 429. `UnsubscribeControllerIT`: GET shows the page and changes nothing, POST (no cookie, no CSRF) unsubscribes the
address, a bad or repeated token is the same 200, the page is not framable and sends no referrer, the route is not in the OpenAPI document. `UnsubscribeRateLimitIT` likewise.

**Not covered and cannot be vouched for:** a request that Amazon SNS genuinely signed (the accepted-SES path is covered by the service tests with a fake verifier; the real verifier by `Integrations.Messaging.Tests` with a locally minted certificate);
anything with a real provider; PostgreSQL behaviour (the InMemory provider is case-sensitive, has no foreign keys and no SQL translation); the `X-Forwarded-For` partitioning of the rate limiters (needs a trusted proxy address).

## The OpenAPI contract (`ApiSpecTest`)

`Website/openapi.json` **does not exist yet**, and must not be hand-written: it is the API's own output. From `src/`, once an SDK is available:
`dotnet test Nullref.RecruiterCrm.WebsiteApi.Tests -c Debug --filter FullyQualifiedName~ApiSpecTest` writes it (Debug regenerates whenever it differs). Commit it with the website's generated client. In Release the test **fails** while the file is missing
or stale, which is the honest state until then. The test locates the `Nullref.RecruiterCrm.Website` folder above the test binaries and returns the file's path whether or not the file exists.

## Deviations (do not fix these back)

- No fake authentication handler (see above).
- The factory seeds a small cast directly through `DataContext`, not with `MockData` (step 14 exists now; the factory keeps its small cast on purpose). `MockData` is still referenced by the csproj for when the ITs want the demo dataset.
- `RecurringJobs:Enabled=false`, `NpiData:BaseUrl=""`, kill switches off: a test must not start timers, call NpiData or send anything.
- Rate limits are lifted in the factory (100000) and lowered in a subclass only by the classes that test a limit (`ExtraSettings`).

## Known gaps / verification status

- **Nothing here has been compiled, restored or run** (no .NET SDK was available). Every API name was checked against the sources, not a compiler.
- **Settings injected by `ConfigureAppConfiguration`** (signing key, rate limits, Twilio URLs) must reach `Startup` and the installers *before* they read configuration. The reference app relies on the same pattern with the same Startup shape and it works there on .NET 10; if the first run
  says `Jwt:SigningKey is not configured`, the in-memory settings are arriving too late and the fix is to pass them as environment variables set in the factory's constructor.
- `StartupTests` run `Startup.ConfigureServices` against a bare `ServiceCollection` (no host) for the configuration guards. That also runs every installer; if one needs a service only a host provides, those tests fail for the wrong reason and should move to booting a factory with the bad setting.
- The `TheGate_LetsARoleWithThePermissionThrough` rows assert "< 500" for requests with ids that do not exist; a service that throws something unmapped for a missing row would fail them, and that would be a real finding.
- The required named service and webhook tests were checked by name against `Services.Core.Tests` and all exist: no SMS without consent (`CanContact_SmsWithoutAnyConsentRecord...`, `Dispatch_SmsWithoutConsent_IsNeverSent...`), a suppressed address is never sent to even when enrolled (`Dispatch_SuppressedAddress_IsNeverSentEvenWhenConsentedAndEnrolled`), STOP withdraws consent and stops every enrolment for the number (`ReceiveTwilioReply_StopKeyword_...`, `OptOut_StopsEveryActive...`), quiet hours in the recipient's zone (`CanContact_SmsBeforeEightInTheRecipientsZone...`), another recruiter's prospect is not found (many), a bad signature is rejected and a replayed delivery update is idempotent (`ReceiveTwilioStatus_*`, `ReceiveSes_*`). They were not re-run (nothing can be).
