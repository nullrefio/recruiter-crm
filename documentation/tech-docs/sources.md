# Sources

What this project reads from, and what each source does and does not give. Written from the
reference repos' own `AGENTS.md` and generated client on 2026-10-24. **Nothing here was run**: no
.NET SDK was available when this was written, so every statement is read from code and docs. The integrations built since (NpiData step 5, HireHub step 11) have never met the real services. The data flow between all the sites is in [`ecosystem.md`](ecosystem.md).

## NpiData (prospect search)

- Client: `Nullref.NpiData.ApiClient` (generated, `C:\code\npi\src\Nullref.NpiData.ApiClient\model.g.cs`).
  Search is `ProviderGetAsync(...)` returning `ProviderListModelPaginatedResponseModel`; one
  provider is `ProviderGetAsync(string npi)` returning `ProviderModel`.
- Filters this project will use: `entityTypeFilter` (individuals only), `credentialFilter`,
  `stateFilter`, `city`, `postalCode`, `nearPostalCode` + `radiusMiles` (distance), `taxonomyFilter`,
  `primaryTaxonomyOnly`, `specialty`, `status` (active), `exclusionStatus`, `pageNumber`,
  `pageSize`, `order`, `search`.
- Fields used: name, NPI, credential, primary taxonomy and specialty, practice address,
  **practice** phone, `DistanceMiles`.
- **Not available from NPPES:** personal email, mobile number. So a prospect has no contact
  point until a recruiter enters one or the prospect gives one (decision D6). A practice phone is
  stored as kind `Practice`, labelled "practice line", and is never texted.
- **Signature risk:** the positional parameter list of `ProviderGetAsync` changes whenever NpiData
  adds a filter (NpiData's `AGENTS.md` says external callers should use named arguments). The
  gateway (step 5) must call it with named arguments only.
- **Implemented in step 5** as `Features/Sourcing` in `Services.Core`: the gateway passes all 51 parameters by name (the
  generated method has no defaults), fixes individuals / active / not excluded / practice address, and never throws. Still
  never run against a real NpiData.
- NpiData state of verification is its own: the full 9.5M-row load had not been run when this was
  read. Search results are only as good as its data.

## HireHub (hand-off)

- Pattern to copy: the reference app's HireHub integration project.
- Candidate push: `_client.Candidates.UpsertBatchAsync(null, new BatchUpsertIntegrationCandidatesModel { Items = [...] })`
  with `BatchIntegrationCandidateItemModel` carrying `ExternalId` (the row's own `Id`, "D" format
  Guid), `FirstName`, `LastName`, `Email`, `Phone`, `SourceUpdatedAt` (UTC). There is no
  single-item write: a push of one is a batch of one. Batch limit for candidates is 250.
- Behaviour to keep: services never throw to the caller (a result object carries the outcome and
  HireHub error code); the integration is off until `Hirehub:Enabled` and a token exist; the token
  is stored encrypted (`ISecretProtector`); `SourceUpdatedAt` makes repeated pushes safe.
- **Gap, handled in step 11:** a prospect without a personal email cannot be pushed (HireHub candidate `Email` is
  required in the reference app mapper). `HandoffService.HandOff` refuses with a clear message rather
  than invent an address, and the sync fails a row whose email has since gone without calling HireHub.
- **Step 11 differences from the reference app:** the token comes from configuration only (no encrypted store, no admin screen); the queue is the `handoff` table and the timer is `HandoffSyncJob`; no 429 wait-and-retry (a 429 stops the run, the next interval retries). Only candidates are pushed. Never run against HireHub, and the real gateway has no test. See `src/Nullref.RecruiterCrm.Integrations.Hirehub/AGENTS.md`.
- The generated package `Nullref.HireHub.IntegrationApi.ApiClient` comes from https://nuget.nullref.io;
  this repo pins it at 2026.1227.2135 (`src/Directory.Packages.props`).

## Open job data (phase 4, optional)

The job boards were read in step 17. Their search contracts differ and none is wired in; the findings and the design are in [`phase4-extras.md`](phase4-extras.md). Status: planned, not built.
